using System.Net;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Didww;
using SmsBridge.Providers.Semaphore;

namespace SmsBridge.ProviderTests;

public sealed class HeadersFirstResponseTests
{
    [Theory]
    [InlineData(SmsProviderType.Didww, HttpStatusCode.Unauthorized, "401", false, false)]
    [InlineData(SmsProviderType.Didww, HttpStatusCode.TooManyRequests, "429", true, false)]
    [InlineData(SmsProviderType.Didww, HttpStatusCode.ServiceUnavailable, "503", true, true)]
    [InlineData(SmsProviderType.Didww, HttpStatusCode.Created, null, true, true)]
    [InlineData(SmsProviderType.Semaphore, HttpStatusCode.Unauthorized, "401", false, false)]
    [InlineData(SmsProviderType.Semaphore, HttpStatusCode.TooManyRequests, "429", true, false)]
    [InlineData(SmsProviderType.Semaphore, HttpStatusCode.ServiceUnavailable, "503", true, true)]
    [InlineData(SmsProviderType.Semaphore, HttpStatusCode.OK, null, true, true)]
    public async Task SendAsync_TruncatedBody_PreservesClassification(
        SmsProviderType providerType, HttpStatusCode status, string? code, bool transient, bool ambiguous)
    {
        var attemptedRead = false;
        using var handler = new MockHttpMessageHandler();
        var provider = BuildProvider(providerType, handler, status, new TestResponseBody(_ =>
        {
            attemptedRead = true;
            return Task.FromException(new IOException("Sensitive transport detail"));
        }));

        var result = await provider.SendAsync(new SmsMessage { To = "+639171234567", Body = "Hello" });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("Sensitive transport detail");
        attemptedRead.Should().Be(code is null);
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(SmsProviderType.Didww, HttpStatusCode.Created, "DIDWW")]
    [InlineData(SmsProviderType.Semaphore, HttpStatusCode.OK, "Semaphore")]
    public async Task SendAsync_TimeoutAlsoCoversTheSuccessfulResponseBody(
        SmsProviderType providerType, HttpStatusCode status, string providerName)
    {
        using var handler = new MockHttpMessageHandler();
        var provider = BuildProvider(providerType, handler, status,
            new TestResponseBody(token => Task.Delay(Timeout.InfiniteTimeSpan, token)),
            TimeSpan.FromMilliseconds(250));

        var result = await provider.SendAsync(new SmsMessage { To = "+639171234567", Body = "Hello" })
            .WaitAsync(TimeSpan.FromSeconds(5));

        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
        result.ErrorMessage.Should().Be($"{providerName} HTTP request timed out.");
        handler.VerifyNoOutstandingExpectation();
    }

    private static ISmsProvider BuildProvider(SmsProviderType providerType, MockHttpMessageHandler handler,
        HttpStatusCode status, HttpContent content, TimeSpan? timeout = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        var client = handler.ToHttpClient();
        if (timeout.HasValue)
            client.Timeout = timeout.Value;

        var (clientName, url, provider) = providerType switch
        {
            SmsProviderType.Didww => (HttpClientNames.Didww, "https://sms-out.didww.com/outbound_messages",
                (ISmsProvider)new DidwwSmsProvider("didww",
                    new DidwwOptions { Username = "fixture", Password = "fixture", From = "+12025550100" },
                    factory)),
            SmsProviderType.Semaphore => (HttpClientNames.Semaphore, "https://api.semaphore.co/api/v4/messages",
                new SemaphoreSmsProvider("semaphore", new SemaphoreOptions { ApiKey = "fixture" }, factory)),
            _ => throw new ArgumentOutOfRangeException(nameof(providerType))
        };

        factory.CreateClient(clientName).Returns(client);
        handler.Expect(HttpMethod.Post, url).Respond(_ => new HttpResponseMessage(status) { Content = content });
        return provider;
    }

    private sealed class TestResponseBody(Func<CancellationToken, Task> write) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            write(CancellationToken.None);

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context,
            CancellationToken cancellationToken) => write(cancellationToken);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
