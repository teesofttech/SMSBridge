using System.Net;
using System.Text;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Gupshup;

namespace SmsBridge.ProviderTests;

public sealed class GupshupProviderTests
{
    private const string SendUrl = "https://enterprise.smsgupshup.com/GatewayAPI/rest";
    private const string Recipient = "+919812345678";
    private const string Message = "Hello & welcome + café?";
    private const string Accepted =
        """{"response":{"id":"3869883567851245362-185737","phone":"919812345678","details":"","status":"success"}}""";

    [Theory]
    [InlineData(null, "SMSBRG")]
    [InlineData(" ", "SMSBRG")]
    [InlineData("MYAPP", "MYAPP")]
    public async Task SendAsync_PostsFormEncodedPayloadWithCredentialsInTheBody(string? from, string expectedSender)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            // Credentials belong in the body: a query string would reach request-line logs.
            .With(request => request.RequestUri!.Query.Length == 0)
            .With(request => request.Headers.Authorization is null)
            .Respond(async request =>
            {
                request.Content!.Headers.ContentType!.MediaType
                    .Should().Be("application/x-www-form-urlencoded");
                var form = ParseForm(await request.Content.ReadAsStringAsync());
                form.Should().BeEquivalentTo(new Dictionary<string, string>
                {
                    ["method"] = "sendMessage",
                    ["send_to"] = "919812345678",
                    ["msg"] = Message,
                    ["msg_type"] = "TEXT",
                    ["mask"] = expectedSender,
                    ["userid"] = "2000123456",
                    ["password"] = "secret-fixture",
                    ["auth_scheme"] = "PLAIN",
                    ["v"] = "1.1",
                    ["format"] = "JSON"
                });

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(Accepted, Encoding.UTF8, "application/json")
                };
            });

        var result = await BuildProvider(handler)
            .SendAsync(new SmsMessage { To = Recipient, From = from, Body = Message });

        result.Success.Should().BeTrue();
        result.Provider.Should().Be("gupshup");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("3869883567851245362-185737");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("+447700900001", "00447700900001")]
    [InlineData("447700900001", "00447700900001")]
    [InlineData("00447700900001", "00447700900001")]
    [InlineData("+919812345678", "919812345678")]
    [InlineData("919812345678", "919812345678")]
    [InlineData("9812345678", "9812345678")]
    public async Task SendAsync_FormatsOneDomesticOrInternationalRecipient(string to, string expected)
    {
        string? sentTo = null;
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(async request =>
        {
            var form = ParseForm(await request.Content!.ReadAsStringAsync());
            sentTo = form["send_to"];
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(Accepted, Encoding.UTF8, "application/json")
            };
        });

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = to, Body = Message });

        result.Success.Should().BeTrue();
        sentTo.Should().Be(expected);
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("नमस्ते", "Unicode_Text")]
    [InlineData("Hi 👋", "Unicode_Text")]
    [InlineData("Plain text", "TEXT")]
    public async Task SendAsync_SelectsMessageTypeFromTheBody(string body, string expectedType)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(async request =>
        {
            var form = ParseForm(await request.Content!.ReadAsStringAsync());
            form["msg_type"].Should().Be(expectedType);
            form["msg"].Should().Be(body);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(Accepted, Encoding.UTF8, "application/json")
            };
        });

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = body });

        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_ProviderError_IsNonTransientAndDoesNotEchoProviderText()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json",
            """{"response":{"id":"105","phone":"","details":"Sensitive provider text","status":"error"}}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("105");
        result.ProviderMessageId.Should().BeNull();
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("Sensitive provider text");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "400", false, false)]
    [InlineData(HttpStatusCode.Unauthorized, "401", false, false)]
    [InlineData(HttpStatusCode.Forbidden, "403", false, false)]
    [InlineData(HttpStatusCode.RequestTimeout, "408", true, true)]
    [InlineData(HttpStatusCode.TooManyRequests, "429", true, false)]
    [InlineData(HttpStatusCode.InternalServerError, "500", true, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "503", true, true)]
    public async Task SendAsync_MapsHttpErrorsWithoutEchoingProviderPayload(
        HttpStatusCode status, string code, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .Respond(status, "text/plain", "Sensitive provider text");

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
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{"response":{"status":"success"}}""")]
    public async Task SendAsync_MarksUnexpectedAcknowledgementsAsAmbiguous(string body)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json", body);

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().BeNull();
        result.MayHaveBeenAccepted.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("+919812345678,+919812345679")]
    [InlineData("919812345678|919812345679")]
    public async Task SendAsync_RecipientList_IsRejectedBeforeAnyRequestIsSent(string to)
    {
        using var handler = new MockHttpMessageHandler();

        var result = await BuildProvider(handler)
            .SendAsync(new SmsMessage { To = to, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("recipient_list_rejected");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("919812345678");
        handler.GetMatchCount(handler.Fallback).Should().Be(0);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "401", false, false, false)]
    [InlineData(HttpStatusCode.TooManyRequests, "429", true, false, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "503", true, true, false)]
    [InlineData(HttpStatusCode.OK, null, true, true, true)]
    public async Task SendAsync_TruncatedBody_PreservesClassification(HttpStatusCode status, string? code,
        bool transient, bool ambiguous, bool bodyRead)
    {
        var attemptedRead = false;
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(_ => new HttpResponseMessage(status)
        {
            Content = new TestResponseBody(_ =>
            {
                attemptedRead = true;
                return Task.FromException(new IOException("Sensitive transport detail"));
            })
        });

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("Sensitive transport detail");
        attemptedRead.Should().Be(bodyRead);
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_TimeoutAlsoCoversTheSuccessfulResponseBody()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new TestResponseBody(token => Task.Delay(Timeout.InfiniteTimeSpan, token))
        });

        var result = await BuildProvider(handler, TimeSpan.FromMilliseconds(250))
            .SendAsync(new SmsMessage { To = Recipient, Body = Message })
            .WaitAsync(TimeSpan.FromSeconds(5));

        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
        result.ErrorMessage.Should().Be("Gupshup HTTP request timed out.");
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
        result.ErrorMessage.Should().Be("Gupshup HTTP request failed.");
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
        result.ErrorMessage.Should().Be("Gupshup HTTP request timed out.");
    }

    [Fact]
    public async Task SendAsync_CallerCancellation_Propagates()
    {
        using var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json", Accepted);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var act = () => BuildProvider(handler).SendAsync(
            new SmsMessage { To = Recipient, Body = Message }, cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private static Dictionary<string, string> ParseForm(string body) =>
        body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(
                parts => WebUtility.UrlDecode(parts[0]),
                parts => parts.Length == 2 ? WebUtility.UrlDecode(parts[1]) : string.Empty);

    private static GupshupSmsProvider BuildProvider(MockHttpMessageHandler handler, TimeSpan? timeout = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        var client = handler.ToHttpClient();
        if (timeout.HasValue)
            client.Timeout = timeout.Value;
        factory.CreateClient(HttpClientNames.Gupshup).Returns(client);
        return new GupshupSmsProvider("gupshup",
            new GupshupOptions { UserId = "2000123456", Password = "secret-fixture", From = "SMSBRG" }, factory);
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
