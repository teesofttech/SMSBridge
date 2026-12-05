using System.Net;
using System.Text;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Semaphore;

namespace SmsBridge.ProviderTests;

public sealed class SemaphoreProviderTests
{
    private const string SendUrl = "https://api.semaphore.co/api/v4/messages";
    private const string Recipient = "+639171234567";
    private const string Message = "Hello & welcome + café?";
    private const string Accepted =
        """[{"message_id":12345,"recipient":"639171234567","sender_name":"SMSBridge","status":"Pending"}]""";

    [Theory]
    [InlineData(null, "SMSBridge")]
    [InlineData(" ", "SMSBridge")]
    [InlineData("MyApp", "MyApp")]
    public async Task SendAsync_PostsFormEncodedPayloadWithApiKeyInTheBody(string? from, string expectedSender)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            // The API key belongs in the body: a query string would reach request-line logs.
            .With(request => request.RequestUri!.Query.Length == 0)
            .Respond(async request =>
            {
                request.Content!.Headers.ContentType!.MediaType
                    .Should().Be("application/x-www-form-urlencoded");
                var form = ParseForm(await request.Content.ReadAsStringAsync());
                form.Keys.Should().BeEquivalentTo(new[] { "apikey", "number", "message", "sendername" });
                form["apikey"].Should().Be("key-fixture");
                form["number"].Should().Be(Recipient);
                form["message"].Should().Be(Message);
                form["sendername"].Should().Be(expectedSender);

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(Accepted, Encoding.UTF8, "application/json")
                };
            });

        var result = await BuildProvider(handler)
            .SendAsync(new SmsMessage { To = Recipient, From = from, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("12345");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_WithoutConfiguredSender_OmitsSenderNameSoSemaphoreUsesTheAccountDefault()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(async request =>
        {
            var form = ParseForm(await request.Content!.ReadAsStringAsync());
            form.Keys.Should().BeEquivalentTo(new[] { "apikey", "number", "message" });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(Accepted, Encoding.UTF8, "application/json")
            };
        });

        var result = await BuildProvider(handler, senderName: null)
            .SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("queued", SmsDeliveryStatus.Queued)]
    [InlineData("Queued", SmsDeliveryStatus.Queued)]
    [InlineData("pending", SmsDeliveryStatus.Accepted)]
    [InlineData("Pending", SmsDeliveryStatus.Accepted)]
    [InlineData("sent", SmsDeliveryStatus.Sent)]
    [InlineData("Sent", SmsDeliveryStatus.Sent)]
    [InlineData("something-new", SmsDeliveryStatus.Accepted)]
    public async Task SendAsync_MapsAcceptanceStatusesWithoutClaimingDelivery(
        string providerStatus, SmsDeliveryStatus expected)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json",
            $$"""[{"message_id":777,"status":"{{providerStatus}}"}]""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(expected);
        result.ProviderMessageId.Should().Be("777");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_LongBodySplitIntoSegments_ReportsTheFirstRecordOnce()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json",
            """[{"message_id":501,"status":"Pending"},{"message_id":502,"status":"Pending"}]""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("501");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("failed")]
    [InlineData("Failed")]
    [InlineData("refunded")]
    [InlineData("Refunded")]
    public async Task SendAsync_ProviderRejection_IsNonTransientAndNotAccepted(string providerStatus)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json",
            $$"""[{"message_id":777,"status":"{{providerStatus}}","message":"Sensitive provider text"}]""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(providerStatus.ToLowerInvariant());
        result.ProviderMessageId.Should().BeNull();
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("Sensitive provider text");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "400", false, false)]
    [InlineData(HttpStatusCode.Unauthorized, "401", false, false)]
    [InlineData(HttpStatusCode.PaymentRequired, "402", false, false)]
    [InlineData(HttpStatusCode.Forbidden, "403", false, false)]
    [InlineData(HttpStatusCode.UnprocessableEntity, "422", false, false)]
    [InlineData(HttpStatusCode.RequestTimeout, "408", true, true)]
    [InlineData(HttpStatusCode.TooManyRequests, "429", true, false)]
    [InlineData(HttpStatusCode.InternalServerError, "500", true, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "503", true, true)]
    public async Task SendAsync_MapsHttpErrorsWithoutEchoingProviderPayload(
        HttpStatusCode status, string code, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .Respond(status, "application/json", """{"number":["Sensitive provider text"]}""");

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
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("[[]]")]
    [InlineData("""{"message_id":12345}""")]
    [InlineData("""[{"status":"Pending"}]""")]
    [InlineData("""[{"message_id":null,"status":"Pending"}]""")]
    [InlineData("""[{"message_id":-1,"status":"Pending"}]""")]
    [InlineData("""[{"message_id":" ","status":"Pending"}]""")]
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

    [Fact]
    public async Task SendAsync_CommaInRecipient_IsRejectedBeforeAnyRequestIsSent()
    {
        using var handler = new MockHttpMessageHandler();

        var result = await BuildProvider(handler)
            .SendAsync(new SmsMessage { To = "+639171234567,+639181234567", Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("recipient_list_rejected");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("639171234567");
        handler.GetMatchCount(handler.Fallback).Should().Be(0);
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
        result.ErrorMessage.Should().Be("Semaphore HTTP request failed.");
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
        result.ErrorMessage.Should().Be("Semaphore HTTP request timed out.");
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

    private static SemaphoreSmsProvider BuildProvider(
        MockHttpMessageHandler handler, string? senderName = "SMSBridge")
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(HttpClientNames.Semaphore).Returns(handler.ToHttpClient());
        return new SemaphoreSmsProvider("semaphore",
            new SemaphoreOptions { ApiKey = "key-fixture", SenderName = senderName }, factory);
    }
}
