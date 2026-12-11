using System.Net;
using System.Text;
using System.Text.Json;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.SmsPortal;

namespace SmsBridge.ProviderTests;

public sealed class SmsPortalProviderTests
{
    private const string Auth = "https://rest.smsportal.com/Authentication";
    private const string Send = "https://rest.smsportal.com/v3/BulkMessages";
    private const string Token = """{"token":"token-fixture","schema":"Bearer","expiresInMinutes":1440}""";
    private const string Accepted = """{"statusCode":0,"errors":[],"sendResponse":{"eventId":123456789,"messages":1,"errorReport":{"faults":[]}}}""";

    [Theory]
    [InlineData(null, null, "MYAPP", "Bearer")]
    [InlineData("OTHER", "correlation", "OTHER", "AEG")]
    public async Task SendAsync_AuthenticatesThenSendsOneJsonMessage(string? from, string? customerId, string expectedSender, string scheme)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Auth)
            .WithHeaders("Authorization", "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("client:secret")))
            .Respond("application/json", Token.Replace("Bearer", scheme));
        handler.Expect(HttpMethod.Post, Send).WithHeaders("Authorization", scheme + " token-fixture")
            .Respond(async request =>
            {
                request.RequestUri!.Query.Should().BeEmpty();
                request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
                using var document = JsonDocument.Parse(await request.Content.ReadAsStringAsync());
                var root = document.RootElement;
                root.GetProperty("sendOptions").GetProperty("senderId").GetString().Should().Be(expectedSender);
                var messages = root.GetProperty("messages");
                messages.GetArrayLength().Should().Be(1);
                messages[0].GetProperty("destination").GetString().Should().Be("27820000000");
                messages[0].GetProperty("content").GetString().Should().Be("Hello 👋 & café");
                messages[0].TryGetProperty("customerId", out var id).Should().Be(customerId is not null);
                if (customerId is not null) id.GetString().Should().Be(customerId);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Accepted) };
            });
        var result = await Build(handler).SendAsync(new SmsMessage
        {
            To = "+27820000000", Body = "Hello 👋 & café", From = from,
            Metadata = customerId is null ? null : new Dictionary<string, string> { ["customerId"] = customerId }
        });
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("123456789");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(true, "unknown-review-charset", false)]
    [InlineData(false, "unknown-review-charset", false)]
    [InlineData(true, "utf-8", true)]
    [InlineData(false, "utf-8", true)]
    public async Task ResponseDecoding_PreservesAuthenticationAndSubmissionClassification(
        bool authentication, string charset, bool success)
    {
        using var handler = new MockHttpMessageHandler();
        if (!authentication) handler.Expect(HttpMethod.Post, Auth).Respond("application/json", Token);
        handler.Expect(HttpMethod.Post, authentication ? Auth : Send).Respond(_ =>
        {
            var content = new StringContent(authentication ? Token : Accepted, Encoding.UTF8, "application/json");
            content.Headers.ContentType!.CharSet = charset;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        if (authentication && success)
            handler.Expect(HttpMethod.Post, Send).Respond("application/json", Accepted);

        var result = await Build(handler).SendAsync(Message());

        result.Success.Should().Be(success);
        result.MayHaveBeenAccepted.Should().Be(!success && !authentication);
        if (!success)
        {
            result.IsTransientFailure.Should().Be(authentication);
            if (authentication) result.ErrorCode.Should().Be("auth_invalid_response");
            result.ErrorMessage.Should().NotContain(charset);
            result.ErrorMessage.Should().NotContain("token-fixture");
        }
        else result.ProviderMessageId.Should().Be("123456789");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(true, 408, true, false)]
    [InlineData(true, 401, false, false)]
    [InlineData(true, 429, true, false)]
    [InlineData(true, 503, true, false)]
    [InlineData(false, 401, false, false)]
    [InlineData(false, 429, true, false)]
    [InlineData(false, 408, true, true)]
    [InlineData(false, 503, true, true)]
    public async Task HttpFailures_DistinguishAuthenticationFromSubmission(bool authentication, int status, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        if (!authentication) handler.Expect(HttpMethod.Post, Auth).Respond("application/json", Token);
        handler.Expect(HttpMethod.Post, authentication ? Auth : Send)
            .Respond((HttpStatusCode)status, "text/plain", "private secret and recipient");
        var result = await Build(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be((authentication ? "auth_" : "") + status);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("private");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("not JSON")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("""{"token":"","schema":"Bearer","expiresInMinutes":1440}""")]
    [InlineData("""{"token":"token","schema":"Bearer","expiresInMinutes":0}""")]
    [InlineData("""{"token":"token","schema":"Bad\\r\\nheader","expiresInMinutes":1440}""")]
    [InlineData("""{"token":"token\\r\\nheader","schema":"Bearer","expiresInMinutes":1440}""")]
    public async Task InvalidAuthentication_PreventsSubmission(string body)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Auth).Respond("application/json", body);
        var result = await Build(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("auth_invalid_response");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task TransportFailures_TrackWhetherSubmissionStarted(bool authentication, bool timeout)
    {
        using var handler = new MockHttpMessageHandler();
        if (!authentication) handler.Expect(HttpMethod.Post, Auth).Respond("application/json", Token);
        var request = handler.Expect(HttpMethod.Post, authentication ? Auth : Send);
        if (timeout) request.Throw(new TaskCanceledException());
        else request.Throw(new HttpRequestException("private"));
        var result = await Build(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().Be(!authentication);
        result.ErrorMessage.Should().NotContain("private");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("+27820000000,+27820000001")]
    [InlineData("27820000000|27820000001")]
    [InlineData("++27820000000")]
    [InlineData("local")]
    public async Task InvalidRecipient_DoesNotAuthenticateOrSubmit(string recipient)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Build(handler).SendAsync(new SmsMessage { To = recipient, Body = "Hello" });
        result.ErrorCode.Should().Be("invalid_recipient");
        result.MayHaveBeenAccepted.Should().BeFalse();
        handler.GetMatchCount(handler.Fallback).Should().Be(0);
    }

    [Fact]
    public async Task EachSend_ObtainsANewTokenWithoutReplayingSubmission()
    {
        using var handler = new MockHttpMessageHandler();
        for (var i = 0; i < 2; i++)
        {
            handler.Expect(HttpMethod.Post, Auth).Respond("application/json", Token);
            handler.Expect(HttpMethod.Post, Send).Respond(HttpStatusCode.Unauthorized);
        }
        var provider = Build(handler);
        (await provider.SendAsync(Message())).Success.Should().BeFalse();
        (await provider.SendAsync(Message())).Success.Should().BeFalse();
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task CallerCancellation_Propagates()
    {
        using var handler = new MockHttpMessageHandler();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var act = () => Build(handler).SendAsync(Message(), cancellation.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
        handler.GetMatchCount(handler.Fallback).Should().Be(0);
    }

    [Theory]
    [InlineData(true, 200, true)]
    [InlineData(false, 200, true)]
    [InlineData(false, 401, false)]
    [InlineData(false, 503, false)]
    public async Task InterruptedBodies_PreserveSubmissionAndHttpClassification(bool authentication, int status, bool readBody)
    {
        using var handler = new MockHttpMessageHandler();
        if (!authentication) handler.Expect(HttpMethod.Post, Auth).Respond("application/json", Token);
        var attemptedRead = false;
        handler.Expect(HttpMethod.Post, authentication ? Auth : Send).Respond(_ => new HttpResponseMessage((HttpStatusCode)status)
        {
            Content = new TestResponseBody(_ =>
            {
                attemptedRead = true;
                return Task.FromException(new IOException("private transport details"));
            })
        });
        var result = await Build(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
        attemptedRead.Should().Be(readBody);
        result.MayHaveBeenAccepted.Should().Be(!authentication && status != 401);
        result.IsTransientFailure.Should().Be(status != 401);
        result.ErrorMessage.Should().NotContain("private");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Timeout_CoversResponseBodies(bool authentication)
    {
        using var handler = new MockHttpMessageHandler();
        if (!authentication) handler.Expect(HttpMethod.Post, Auth).Respond("application/json", Token);
        handler.Expect(HttpMethod.Post, authentication ? Auth : Send).Respond(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new TestResponseBody(token => Task.Delay(Timeout.InfiniteTimeSpan, token))
        });
        var factory = Substitute.For<IHttpClientFactory>();
        var client = handler.ToHttpClient();
        client.Timeout = TimeSpan.FromMilliseconds(250);
        factory.CreateClient(HttpClientNames.SmsPortal).Returns(client);
        var provider = new SmsPortalSmsProvider("portal",
            new SmsPortalOptions { ClientId = "client", ApiSecret = "secret", From = "MYAPP" }, factory);
        var result = await provider.SendAsync(Message()).WaitAsync(TimeSpan.FromSeconds(5));
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().Be(!authentication);
    }

    [Theory]
    [InlineData("SENDER_TOO_LONG", null, "invalid_sender")]
    [InlineData(null, "xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx", "invalid_customer_id")]
    public async Task InvalidOverrides_AreRejectedBeforeAuthentication(string? sender, string? customerId, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Build(handler).SendAsync(new SmsMessage
        {
            To = "+27820000000", Body = "Hello", From = sender,
            Metadata = customerId is null ? null : new Dictionary<string, string> { ["customerId"] = customerId }
        });
        result.ErrorCode.Should().Be(code);
        handler.GetMatchCount(handler.Fallback).Should().Be(0);
    }

    private sealed class TestResponseBody(Func<CancellationToken, Task> write) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => write(CancellationToken.None);
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken) => write(cancellationToken);
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
    }

    private static SmsMessage Message() => new() { To = "+27820000000", Body = "Hello" };
    private static SmsPortalSmsProvider Build(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(HttpClientNames.SmsPortal).Returns(_ => handler.ToHttpClient());
        return new("portal", new SmsPortalOptions { ClientId = "client", ApiSecret = "secret", From = "MYAPP" }, factory);
    }
}
