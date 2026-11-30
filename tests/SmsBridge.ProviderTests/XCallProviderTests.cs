using System.Net;
using System.Text.Json;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.XCall;

namespace SmsBridge.ProviderTests;

public sealed class XCallProviderTests
{
    private const string SendUrl = "https://api.xcall.com.ng/v3/sms";
    private const string Recipient = "+2348012345678";
    private const string Message = "Hello & welcome?";
    private const string AuthToken = "dGVzdDp0b2tlbg==";

    [Theory]
    [InlineData(null, "SmsBridge")]
    [InlineData("OtherSender", "OtherSender")]
    public async Task SendAsync_PostsSingleRecipientWithDashboardToken(string? from, string expectedFrom)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .WithHeaders("Authorization", $"Basic {AuthToken}")
            .WithHeaders("Accept", "application/json")
            .With(request => request.RequestUri!.Query.Length == 0 &&
                request.Content?.Headers.ContentType?.MediaType == "application/json")
            .Respond(async request =>
            {
                using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
                var body = json.RootElement;
                body.EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo(new[] { "from", "to", "smsText" });
                body.GetProperty("from").GetString().Should().Be(expectedFrom);
                body.GetProperty("smsText").GetString().Should().Be(Message);
                body.GetProperty("to").EnumerateArray().Select(number => number.GetString()).Should().Equal("2348012345678");

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"result":"OK","broadcastId":"batch","messages":[{"to":"2348012345678","status":"PENDING","messageId":"sms-123"}]}""")
                };
            });

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, From = from, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Queued);
        result.ProviderMessageId.Should().Be("sms-123");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "401", false, false)]
    [InlineData(HttpStatusCode.RequestTimeout, "408", true, true)]
    [InlineData(HttpStatusCode.TooManyRequests, "429", true, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "503", true, true)]
    public async Task SendAsync_MapsHttpErrorsWithoutEchoingProviderPayload(
        HttpStatusCode status, string code, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .Respond(status, "application/json", """{"description":"Sensitive provider text"}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("Sensitive provider text");
        handler.VerifyNoOutstandingExpectation();
    }

    private static XCallSmsProvider BuildProvider(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(HttpClientNames.XCall).Returns(handler.ToHttpClient());
        return new XCallSmsProvider("xcall", new XCallOptions { AuthToken = AuthToken, From = "SmsBridge" }, factory);
    }
}
