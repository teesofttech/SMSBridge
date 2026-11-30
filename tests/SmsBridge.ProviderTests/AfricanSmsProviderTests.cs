using System.Net;
using System.Text.Json.Nodes;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Options;
using SmsBridge.Providers.CelcomAfrica;
using SmsBridge.Providers.EsmsAfrica;
using SmsBridge.Providers.NextSms;
using SmsBridge.Providers.Sendexa;
using SmsBridge.Providers.WinSms;

namespace SmsBridge.ProviderTests;

public sealed class AfricanSmsProviderTests
{
    private const string SendexaUrl = "https://api.sendexa.co/v1/sms/send";
    private const string EsmsUrl = "https://sms.esmsafrica.io/api/messages/send";
    private const string CelcomUrl = "https://isms.celcomafrica.com/api/services/sendsms/";
    private const string NextSmsUrl = "https://messaging-service.co.tz/api/sms/v2/text/single";
    private const string WinSmsUrl = "https://api.winsms.co.za/api/rest/v1/sms/outgoing/send";

    [Theory]
    [InlineData(SmsProviderType.Sendexa, SendexaUrl, "+233555539152", "Override", "Basic test-token",
        """{"to":"+233555539152","from":"Override","message":"Hello & goodbye"}""",
        """{"success":true,"code":"SMS_SENT","data":{"messageId":"MSG-123","delivery":{"provider":{"messageId":"other"}}}}""",
        "MSG-123", SmsDeliveryStatus.Accepted)]
    [InlineData(SmsProviderType.EsmsAfrica, EsmsUrl, "+254712345678", null, "Bearer test-key",
        """{"to":"+254712345678","text":"Hello & goodbye"}""",
        """{"id":"test_123","status":"queued","livemode":false}""",
        "test_123", SmsDeliveryStatus.Queued)]
    [InlineData(SmsProviderType.EsmsAfrica, EsmsUrl, "+254712345678", "Override", "Bearer test-key",
        """{"to":"+254712345678","text":"Hello & goodbye","sender_id":"Override"}""",
        """{"id":"msg_123","status":"submitted"}""",
        "msg_123", SmsDeliveryStatus.Accepted)]
    [InlineData(SmsProviderType.CelcomAfrica, CelcomUrl, "+254712345678", null, null,
        """{"apikey":"test-key","partnerID":"123","mobile":"254712345678","message":"Hello & goodbye","shortcode":"SmsBridge"}""",
        """{"responses":[{"respose-code":200,"mobile":254712345678,"messageid":8290842}]}""",
        "8290842", SmsDeliveryStatus.Accepted)]
    [InlineData(SmsProviderType.NextSms, NextSmsUrl, "+255712345678", null, "Bearer test-key",
        """{"from":"SmsBridge","to":"255712345678","text":"Hello & goodbye"}""",
        """{"messages":[{"to":"255712345678","status":{"groupName":"PENDING"},"messageId":7391827364512378881}]}""",
        "7391827364512378881", SmsDeliveryStatus.Queued)]
    [InlineData(SmsProviderType.WinSms, WinSmsUrl, "+27824444444", null, "test-key",
        """{"message":"Hello & goodbye","recipients":[{"mobileNumber":"27824444444"}],"maxSegments":2}""",
        """{"recipients":[{"mobileNumber":"27824444444","accepted":true,"apiMessageId":2316}]}""",
        "2316", SmsDeliveryStatus.Accepted)]
    public async Task SendAsync_UsesTheDocumentedRequestAndAcknowledgement(
        SmsProviderType type, string url, string destination, string? sender, string? auth,
        string requestBody, string responseBody, string messageId, SmsDeliveryStatus status)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, url).Respond(async request =>
        {
            request.RequestUri!.Query.Should().BeEmpty();
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            request.Headers.Accept.ToString().Should().Be("application/json");
            var actualAuth = request.Headers.TryGetValues("Authorization", out var values) ? values.Single() : null;
            actualAuth.Should().Be(auth);
            var actualBody = JsonNode.Parse(await request.Content.ReadAsStringAsync());
            JsonNode.DeepEquals(actualBody, JsonNode.Parse(requestBody)).Should().BeTrue();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(responseBody) };
        });

        var result = await BuildProvider(type, handler).SendAsync(
            new SmsMessage { To = destination, From = sender, Body = "Hello & goodbye" });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(status);
        result.ProviderMessageId.Should().Be(messageId);
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(SmsProviderType.Sendexa, SendexaUrl, "+233555539152", 422,
        """{"success":false,"code":"SENDER_ID_NOT_APPROVED","message":"Sensitive description"}""",
        "SENDER_ID_NOT_APPROVED", false)]
    [InlineData(SmsProviderType.EsmsAfrica, EsmsUrl, "+254712345678", 200,
        """{"id":"msg_123","status":"failed"}""", "gateway_rejected", false)]
    [InlineData(SmsProviderType.EsmsAfrica, EsmsUrl, "+254712345678", 403,
        """{"error":{"code":"recipient_opted_out","message":"Sensitive description"}}""", "recipient_opted_out", false)]
    [InlineData(SmsProviderType.EsmsAfrica, EsmsUrl, "+254712345678", 409,
        "not JSON", "409", true)]
    [InlineData(SmsProviderType.CelcomAfrica, CelcomUrl, "+254712345678", 200,
        """{"responses":[{"respose-code":1003,"response-description":"Sensitive description"}]}""", "1003", false)]
    [InlineData(SmsProviderType.NextSms, NextSmsUrl, "+255712345678", 422,
        """{"message":"Sensitive description"}""", "422", false)]
    [InlineData(SmsProviderType.NextSms, NextSmsUrl, "+255712345678", 200,
        """{"messages":[{"to":"255712345678","status":{"id":59,"description":"Sensitive description"}}]}""",
        "59", false)]
    [InlineData(SmsProviderType.NextSms, NextSmsUrl, "+255712345678", 200,
        """{"messages":[{"to":"255799999999","status":{"groupName":"PENDING"},"messageId":7391827364512378881}]}""",
        null, true)]
    [InlineData(SmsProviderType.WinSms, WinSmsUrl, "+27824444444", 200,
        """{"recipients":[{"mobileNumber":"27824444444","accepted":false,"acceptError":"OPTEDOUT"}]}""",
        "OPTEDOUT", false)]
    [InlineData(SmsProviderType.WinSms, WinSmsUrl, "+27824444444", 503,
        "not JSON", "503", true)]
    public async Task SendAsync_MapsRejectionsAndAmbiguousAcknowledgements(
        SmsProviderType type, string url, string destination, int status,
        string responseBody, string? code, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, url).Respond((HttpStatusCode)status, "application/json", responseBody);

        var result = await BuildProvider(type, handler).SendAsync(new SmsMessage { To = destination, Body = "Hello" });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.ErrorMessage.Should().NotContain("Sensitive description");
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task WinSms_RejectsAnExplicitSenderOverride()
    {
        using var handler = new MockHttpMessageHandler();

        var result = await BuildProvider(SmsProviderType.WinSms, handler)
            .SendAsync(new SmsMessage { To = "+27824444444", From = "Other", Body = "Hello" });

        result.ErrorCode.Should().Be("sender_unsupported");
        handler.GetMatchCount(handler.Fallback).Should().Be(0);
    }

    private static ISmsProvider BuildProvider(SmsProviderType type, MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient($"SmsBridge.{type}").Returns(handler.ToHttpClient());
        return type switch
        {
            SmsProviderType.Sendexa => new SendexaProvider("sendexa",
                new SendexaOptions { AuthToken = "test-token", From = "SmsBridge" }, factory),
            SmsProviderType.EsmsAfrica => new EsmsAfricaProvider("esms",
                new EsmsAfricaOptions { ApiKey = "test-key" }, factory),
            SmsProviderType.CelcomAfrica => new CelcomAfricaProvider("celcom",
                new CelcomAfricaOptions { ApiKey = "test-key", PartnerId = "123", From = "SmsBridge" }, factory),
            SmsProviderType.NextSms => new NextSmsProvider("nextsms",
                new NextSmsOptions { ApiToken = "test-key", From = "SmsBridge" }, factory),
            SmsProviderType.WinSms => new WinSmsProvider("winsms",
                new WinSmsOptions { ApiKey = "test-key", MaxSegments = 2 }, factory),
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }
}
