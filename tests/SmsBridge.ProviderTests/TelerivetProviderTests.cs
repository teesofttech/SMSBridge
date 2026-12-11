using System.Net;
using System.Text;
using System.Text.Json;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Telerivet;

namespace SmsBridge.ProviderTests;

public sealed class TelerivetProviderTests
{
    private const string ProjectId = "PJ2ad0100821a98bea";
    private const string SendUrl = $"https://api.telerivet.com/v1/projects/{ProjectId}/messages/send";
    private const string ApiKey = "telerivet-key-fixture";
    private const string Recipient = "+16505550123";
    private const string Message = "Hello & welcome – café";
    private const string Accepted = """{"id":"SM1629708e59c5c781","status":"queued","direction":"outgoing"}""";

    private static readonly string BasicAuth = Convert.ToBase64String(Encoding.UTF8.GetBytes(ApiKey + ":"));

    [Theory]
    [InlineData(null)]
    [InlineData("RT2a586298d3412adf")]
    public async Task SendAsync_PostsSmsToProjectWithBasicKeyAndOptionalRoute(string? routeId)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            // The API key must not use the documented api_key query fallback.
            .With(request => request.RequestUri!.Query.Length == 0)
            .WithHeaders("Authorization", $"Basic {BasicAuth}")
            .Respond(async request =>
            {
                request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
                using var json = JsonDocument.Parse(await request.Content.ReadAsStringAsync());
                var root = json.RootElement;
                var expected = new List<string> { "message_type", "to_number", "content" };
                if (routeId is not null) expected.Add("route_id");
                root.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(expected);
                root.GetProperty("message_type").GetString().Should().Be("sms");
                root.GetProperty("to_number").GetString().Should().Be(Recipient);
                root.GetProperty("content").GetString().Should().Be(Message);
                if (routeId is not null) root.GetProperty("route_id").GetString().Should().Be(routeId);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(Accepted, Encoding.UTF8, "application/json")
                };
            });

        var result = await BuildProvider(handler, routeId).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Queued);
        result.ProviderMessageId.Should().Be("SM1629708e59c5c781");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("queued", SmsDeliveryStatus.Queued)]
    [InlineData("failed_queued", SmsDeliveryStatus.Queued)]
    [InlineData("sent", SmsDeliveryStatus.Sent)]
    [InlineData("delivered", SmsDeliveryStatus.Delivered)]
    [InlineData("processing", SmsDeliveryStatus.Accepted)]
    public async Task SendAsync_MapsMessageStatus(string status, SmsDeliveryStatus expected)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json",
            $$"""{"id":"SMabc","status":"{{status}}"}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(expected);
        result.ProviderMessageId.Should().Be("SMabc");
    }

    [Fact]
    public async Task SendAsync_PendingReview_ReturnsScheduledMessageIdAsAccepted()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json",
            """{"status":"pending_review","scheduled_message_id":"SE123","url":"https://telerivet.com/p/x"}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("SE123");
    }

    [Theory]
    [InlineData("failed")]
    [InlineData("cancelled")]
    [InlineData("not_delivered")]
    public async Task SendAsync_TerminalFailureStatus_IsPermanentRejection(string status)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json",
            $$"""{"id":"SMabc","status":"{{status}}","error_message":"Route rejected {{Recipient}}"}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(status);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain(Recipient);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "invalid_param", false, false)]
    [InlineData(HttpStatusCode.Unauthorized, "unauthorized", false, false)]
    [InlineData(HttpStatusCode.PaymentRequired, "payment_required", false, false)]
    [InlineData(HttpStatusCode.NotFound, "not_found", false, false)]
    [InlineData(HttpStatusCode.TooManyRequests, "rate_limited", true, false)]
    [InlineData(HttpStatusCode.InternalServerError, "internal_error", true, true)]
    [InlineData(HttpStatusCode.OK, "invalid_param", false, false)]
    public async Task SendAsync_JsonError_UsesProviderCodeWithoutProviderText(
        HttpStatusCode status, string code, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(status, "application/json",
            $$$"""{"error":{"code":"{{{code}}}","message":"Bad to_number {{{Recipient}}}","param":"to_number"}}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain(Recipient).And.NotContain("to_number");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadGateway, "502", true, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "503", true, true)]
    [InlineData(HttpStatusCode.RequestTimeout, "408", true, true)]
    [InlineData(HttpStatusCode.Forbidden, "403", false, false)]
    public async Task SendAsync_HttpErrorWithoutJson_FallsBackToStatus(
        HttpStatusCode status, string code, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(status, "text/html", $"<html>{Message}</html>");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain(Message);
    }

    [Fact]
    public async Task SendAsync_UnsafeErrorCode_FallsBackToStatus()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.BadRequest, "application/json",
            $$$"""{"error":{"code":"Bad {{{Recipient}}}","message":"x"}}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.ErrorCode.Should().Be("400");
    }

    [Theory]
    [InlineData("not JSON")]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"status":"queued"}""")]
    [InlineData("""{"id":"SMabc"}""")]
    [InlineData("""{"id":" ","status":"queued"}""")]
    [InlineData("""{"status":"pending_review"}""")]
    public async Task SendAsync_MalformedAcknowledgement_IsAmbiguous(string body)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json", body);

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().BeNull();
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData("+16505550123,+16505550124")]
    [InlineData("+1 650 555 0123")]
    [InlineData("")]
    public async Task SendAsync_InvalidRecipient_IsRejectedBeforeAnyRequest(string to)
    {
        using var handler = new MockHttpMessageHandler();

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = to, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("invalid_recipient");
        result.ErrorMessage.Should().NotContain("6505550123");
        handler.GetMatchCount(handler.Fallback).Should().Be(0);
    }

    [Fact]
    public async Task SendAsync_HttpRequestException_IsTransientAndMayHaveBeenAccepted()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Throw(new HttpRequestException("Sensitive transport detail"));

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
        result.ErrorMessage.Should().Be("Telerivet HTTP request failed.");
    }

    [Fact]
    public async Task SendAsync_Timeout_IsTransientAndMayHaveBeenAccepted()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Throw(new TaskCanceledException());

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
        result.ErrorMessage.Should().Be("Telerivet HTTP request timed out.");
    }

    [Fact]
    public async Task SendAsync_CallerCancellation_Propagates()
    {
        using var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json", Accepted);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var act = () => BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message }, cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private static TelerivetSmsProvider BuildProvider(MockHttpMessageHandler handler, string? routeId = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(HttpClientNames.Telerivet).Returns(_ => handler.ToHttpClient());
        return new TelerivetSmsProvider("telerivet",
            new TelerivetOptions { ApiKey = ApiKey, ProjectId = ProjectId, RouteId = routeId }, factory);
    }
}
