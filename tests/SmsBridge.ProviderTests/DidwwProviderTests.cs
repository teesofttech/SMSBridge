using System.Net;
using System.Text;
using System.Text.Json;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Didww;

namespace SmsBridge.ProviderTests;

public sealed class DidwwProviderTests
{
    private const string SendUrl = "https://sms-out.didww.com/outbound_messages";
    private const string Recipient = "+12025550100";
    private const string Message = "Hello & welcome + café?";

    [Theory]
    [InlineData(Recipient, null, "12025550199")]
    [InlineData("12025550100", "+12025550123", "12025550123")]
    [InlineData(Recipient, " ", "12025550199")]
    [InlineData(Recipient, "12025550123", "12025550123")]
    public async Task SendAsync_PostsJsonApiMessageWithBasicAuthentication(
        string recipient, string? from, string expectedSource)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .WithHeaders("Authorization", "Basic dXNlcjpzZWNyZXQ=")
            .With(request => request.RequestUri!.Query.Length == 0 && request.Headers.Accept.Count == 0 &&
                request.Content?.Headers.ContentType?.ToString() == "application/vnd.api+json" &&
                request.Content.Headers.ContentType.CharSet is null)
            .Respond(async request =>
            {
                using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
                var data = json.RootElement.GetProperty("data");
                json.RootElement.EnumerateObject().Select(property => property.Name).Should().Equal("data");
                data.EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo(new[] { "type", "attributes" });
                data.GetProperty("type").GetString().Should().Be("outbound_messages");
                var attributes = data.GetProperty("attributes");
                attributes.EnumerateObject().Select(property => property.Name)
                    .Should().BeEquivalentTo(new[] { "destination", "source", "content" });
                attributes.GetProperty("destination").GetString().Should().Be("12025550100");
                attributes.GetProperty("source").GetString().Should().Be(expectedSource);
                attributes.GetProperty("content").GetString().Should().Be(Message);

                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent("""{"data":{"type":"outbound_messages","id":"msg-123"}}""",
                        Encoding.UTF8, "application/vnd.api+json")
                };
            });

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = recipient, From = from, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("msg-123");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "400", false, false)]
    [InlineData(HttpStatusCode.Unauthorized, "401", false, false)]
    [InlineData(HttpStatusCode.Forbidden, "403", false, false)]
    [InlineData(HttpStatusCode.UnsupportedMediaType, "415", false, false)]
    [InlineData(HttpStatusCode.RequestTimeout, "408", true, true)]
    [InlineData(HttpStatusCode.TooManyRequests, "429", true, false)]
    [InlineData(HttpStatusCode.InternalServerError, "500", true, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "503", true, true)]
    public async Task SendAsync_MapsHttpErrorsWithoutEchoingProviderPayload(
        HttpStatusCode status, string code, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .Respond(status, "application/vnd.api+json",
                """{"errors":[{"title":"Sensitive provider text","detail":"Sensitive provider text"}]}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("Sensitive provider text");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("not JSON")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"data":null}""")]
    [InlineData("""{"data":[]}""")]
    [InlineData("""{"data":{"type":"outbound_messages"}}""")]
    [InlineData("""{"data":{"type":"outbound_messages","id":42}}""")]
    [InlineData("""{"data":{"type":"outbound_messages","id":" "}}""")]
    public async Task SendAsync_MarksUnexpectedAcknowledgementsAsAmbiguous(string body)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.Created, "application/vnd.api+json", body);

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().BeNull();
        result.MayHaveBeenAccepted.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_HttpRequestException_IsTransientAndMayHaveBeenAccepted()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Throw(new HttpRequestException("Sensitive transport detail"));

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
        result.ErrorMessage.Should().Be("DIDWW HTTP request failed.");
    }

    [Fact]
    public async Task SendAsync_Timeout_IsTransientAndMayHaveBeenAccepted()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Throw(new TaskCanceledException());

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
        result.ErrorMessage.Should().Be("DIDWW HTTP request timed out.");
    }

    [Fact]
    public async Task SendAsync_CallerCancellation_Propagates()
    {
        using var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.Created);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var act = () => BuildProvider(handler).SendAsync(
            new SmsMessage { To = Recipient, Body = Message }, cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private static DidwwSmsProvider BuildProvider(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(HttpClientNames.Didww).Returns(handler.ToHttpClient());
        return new DidwwSmsProvider("didww",
            new DidwwOptions { Username = "user", Password = "secret", From = "+12025550199" }, factory);
    }
}
