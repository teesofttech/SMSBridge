using System.Net;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Jusibe;

namespace SmsBridge.ProviderTests;

public sealed class JusibeProviderTests
{
    private const string SendUrl = "https://jusibe.com/smsapi/send_sms";
    private const string Recipient = "+2348012345678";
    private const string Message = "Hello & welcome + café?";

    [Theory]
    [InlineData(Recipient, null, "SmsBridge")]
    [InlineData("08012345678", "OtherSender", "OtherSender")]
    public async Task SendAsync_PostsUrlEncodedFormWithBasicAuthentication(
        string recipient, string? from, string expectedFrom)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .WithHeaders("Authorization", "Basic a2V5OnRva2Vu")
            .WithHeaders("Accept", "application/json")
            .With(request => request.RequestUri!.Query.Length == 0 &&
                request.Content?.Headers.ContentType?.MediaType == "application/x-www-form-urlencoded")
            .WithContent($"to=08012345678&from={expectedFrom}&message=Hello+%26+welcome+%2B+caf%C3%A9%3F")
            .Respond("application/json", """{"status":"Sent","message_id":"sms-123","sms_credits_used":1}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = recipient, From = from, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Sent);
        result.ProviderMessageId.Should().Be("sms-123");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "400", false, false)]
    [InlineData(HttpStatusCode.Unauthorized, "401", false, false)]
    [InlineData(HttpStatusCode.RequestTimeout, "408", true, true)]
    [InlineData(HttpStatusCode.TooManyRequests, "429", true, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "503", true, true)]
    public async Task SendAsync_MapsHttpErrorsWithoutEchoingProviderPayload(
        HttpStatusCode status, string code, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .Respond(status, "application/json", """{"error":"Sensitive provider text"}""");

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
    [InlineData("""{"status":"Sent"}""")]
    [InlineData("""{"status":"Sent","message_id":42}""")]
    [InlineData("""{"status":"Sent","message_id":" "}""")]
    [InlineData("""{"status":"UNKNOWN","message_id":"sms-123"}""")]
    public async Task SendAsync_MarksUnexpectedAcknowledgementsAsAmbiguous(string body)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond("application/json", body);

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().BeNull();
        result.MayHaveBeenAccepted.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    private static JusibeSmsProvider BuildProvider(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(HttpClientNames.Jusibe).Returns(handler.ToHttpClient());
        return new JusibeSmsProvider("jusibe",
            new JusibeOptions { PublicKey = "key", AccessToken = "token", From = "SmsBridge" }, factory);
    }
}
