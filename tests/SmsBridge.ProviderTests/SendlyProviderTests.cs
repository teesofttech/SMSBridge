using System.Net;
using System.Text;
using System.Text.Json;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Sendly;

namespace SmsBridge.ProviderTests;

public sealed class SendlyProviderTests
{
    private const string SendUrl = "https://sendly.ng/api/v1/messages/send";
    private const string ApiKey = "pk_fixture.secret_fixture";
    private const string Recipient = "+2348012345678";
    private const string Message = "Your OTP is 123456 – café";
    private const string Accepted = """{"data":{"messageId":"clx1abc","status":"SUBMITTED"}}""";

    [Theory]
    [InlineData(null, "SMSBridge")]
    [InlineData(" ", "SMSBridge")]
    [InlineData("MyApp", "MyApp")]
    public async Task SendAsync_PostsJsonWithBearerKeyIdempotencyKeyAndSenderMapping(string? from, string expectedSender)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .With(request => request.RequestUri!.Query.Length == 0)
            .WithHeaders("Authorization", $"Bearer {ApiKey}")
            .Respond(async request =>
            {
                request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
                request.Headers.GetValues("Idempotency-Key").Should().ContainSingle()
                    .Which.Should().MatchRegex("^[0-9a-f]{32}$");
                using var json = JsonDocument.Parse(await request.Content.ReadAsStringAsync());
                var root = json.RootElement;
                root.EnumerateObject().Select(p => p.Name).Should()
                    .BeEquivalentTo("channel", "senderId", "route", "recipient", "content");
                root.GetProperty("channel").GetString().Should().Be("sms");
                root.GetProperty("senderId").GetString().Should().Be(expectedSender);
                root.GetProperty("route").GetString().Should().Be("TRANSACTIONAL");
                root.GetProperty("recipient").GetString().Should().Be(Recipient);
                root.GetProperty("content").GetString().Should().Be(Message);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(Accepted, Encoding.UTF8, "application/json")
                };
            });

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, From = from, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("clx1abc");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_UsesConfiguredRoute()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(async request =>
        {
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            json.RootElement.GetProperty("route").GetString().Should().Be("PROMOTIONAL");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Accepted) };
        });

        var result = await BuildProvider(handler, route: "PROMOTIONAL")
            .SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_UsesCallerIdempotencyKeyFromMetadata()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .WithHeaders("Idempotency-Key", "order-42-otp")
            .Respond(HttpStatusCode.OK, "application/json", Accepted);

        var result = await BuildProvider(handler).SendAsync(new SmsMessage
        {
            To = Recipient, Body = Message,
            Metadata = new Dictionary<string, string> { ["idempotencyKey"] = "order-42-otp" }
        });

        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_GeneratesDistinctIdempotencyKeysPerSend()
    {
        var keys = new List<string>();
        using var handler = new MockHttpMessageHandler();
        handler.When(HttpMethod.Post, SendUrl).Respond(request =>
        {
            keys.Add(request.Headers.GetValues("Idempotency-Key").Single());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Accepted) };
        });
        var provider = BuildProvider(handler);

        await provider.SendAsync(new SmsMessage { To = Recipient, Body = Message });
        await provider.SendAsync(new SmsMessage { To = Recipient, Body = Message });

        keys.Should().HaveCount(2).And.OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("line\nbreak")]
    public async Task SendAsync_InvalidIdempotencyKey_IsRejectedBeforeAnyRequest(string key)
    {
        using var handler = new MockHttpMessageHandler();

        var result = await BuildProvider(handler).SendAsync(new SmsMessage
        {
            To = Recipient, Body = Message,
            Metadata = new Dictionary<string, string> { ["idempotencyKey"] = key }
        });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("invalid_idempotency_key");
        result.MayHaveBeenAccepted.Should().BeFalse();
        handler.GetMatchCount(handler.Fallback).Should().Be(0);
    }

    [Theory]
    [InlineData("QUEUED", SmsDeliveryStatus.Queued)]
    [InlineData("SENT", SmsDeliveryStatus.Sent)]
    [InlineData("SUBMITTED", SmsDeliveryStatus.Accepted)]
    [InlineData("SOMETHING_NEW", SmsDeliveryStatus.Accepted)]
    public async Task SendAsync_MapsAcceptanceStatusesWithoutClaimingDelivery(string status, SmsDeliveryStatus expected)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json",
            $$$"""{"data":{"messageId":"m-1","status":"{{{status}}}"}}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(expected);
        result.ProviderMessageId.Should().Be("m-1");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "SEND_FAILED")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "SEND_FAILED")]
    [InlineData(HttpStatusCode.OK, "SEND_FAILED")]
    public async Task SendAsync_StructuredRejection_IsPermanentAndOmitsProviderText(HttpStatusCode status, string code)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(status, "application/json",
            $$$"""{"error":{"code":"{{{code}}}","message":"Sender ID for {{{Recipient}}} is not approved"}}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain(Recipient).And.NotContain("approved");
    }

    [Theory]
    [InlineData("FAILED")]
    [InlineData("rejected")]
    public async Task SendAsync_FailedStatusInData_IsRejection(string status)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json",
            $$$"""{"data":{"messageId":"m-1","status":"{{{status}}}"}}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(status.ToLowerInvariant());
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "400", false, false)]
    [InlineData(HttpStatusCode.Unauthorized, "401", false, false)]
    [InlineData(HttpStatusCode.Forbidden, "403", false, false)]
    [InlineData(HttpStatusCode.RequestTimeout, "408", true, true)]
    [InlineData(HttpStatusCode.TooManyRequests, "429", true, false)]
    [InlineData(HttpStatusCode.InternalServerError, "500", true, true)]
    [InlineData(HttpStatusCode.BadGateway, "502", true, true)]
    public async Task SendAsync_MapsHttpErrorsWithoutEchoingProviderPayload(
        HttpStatusCode status, string code, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .Respond(status, "text/plain", $"Sensitive {Recipient} {Message}");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain(Recipient).And.NotContain(Message);
    }

    [Theory]
    [InlineData("""{"error":{"code":"leaked +2348012345678","message":"x"}}""", "400")]
    [InlineData("""{"error":{"code":42}}""", "400")]
    [InlineData("""{"error":"SEND_FAILED"}""", "400")]
    public async Task SendAsync_UnsafeOrMalformedErrorCodes_FallBackToHttpStatus(string body, string expected)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.BadRequest, "application/json", body);

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.ErrorCode.Should().Be(expected);
    }

    [Theory]
    [InlineData("not JSON")]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"data":null}""")]
    [InlineData("""{"data":{"status":"SUBMITTED"}}""")]
    [InlineData("""{"data":{"messageId":" ","status":"SUBMITTED"}}""")]
    [InlineData("""{"messageId":"clx1","status":"SUBMITTED"}""")]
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

    [Fact]
    public async Task SendAsync_UnsupportedResponseCharset_IsAmbiguous()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(_ =>
        {
            var content = new ByteArrayContent(Encoding.UTF8.GetBytes(Accepted));
            content.Headers.TryAddWithoutValidation("Content-Type", "application/json; charset=x-unknown");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData("+2348012345678,+2348012345679")]
    [InlineData("08012345678 ")]
    [InlineData("+234-801-234")]
    [InlineData("12345")]
    [InlineData("")]
    public async Task SendAsync_InvalidRecipient_IsRejectedBeforeAnyRequest(string to)
    {
        using var handler = new MockHttpMessageHandler();

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = to, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("invalid_recipient");
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("2348012345678");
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
        result.ErrorMessage.Should().Be("Sendly HTTP request failed.");
    }

    [Fact]
    public async Task SendAsync_Timeout_IsTransientAndMayHaveBeenAccepted()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Throw(new TaskCanceledException());

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
        result.ErrorMessage.Should().Be("Sendly HTTP request timed out.");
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

    private static SendlySmsProvider BuildProvider(MockHttpMessageHandler handler, string route = "TRANSACTIONAL")
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(HttpClientNames.Sendly).Returns(_ => handler.ToHttpClient());
        return new SendlySmsProvider("sendly",
            new SendlyOptions { ApiKey = ApiKey, SenderId = "SMSBridge", Route = route }, factory);
    }
}
