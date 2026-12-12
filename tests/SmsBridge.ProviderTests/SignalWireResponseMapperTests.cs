using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.SignalWire;

namespace SmsBridge.ProviderTests;

public sealed class SignalWireResponseMapperTests
{
    // Compatibility API "Create a Message" 201 example, checked 12 December 2026. The documented example
    // carries error_code/error_message alongside status "queued"; status governs the outcome.
    internal const string Created = """
        {"account_sid":"ea108133-d6b3-407c-9536-9fad8a929a6a","api_version":"2010-04-01","body":"Hello World!",
         "num_segments":1,"num_media":1,"date_created":"Mon, 13 Aug 2018 21:38:46 +0000",
         "date_sent":"Mon, 13 Aug 2018 21:38:46 +0000","date_updated":"Mon, 13 Aug 2018 21:38:46 +0000",
         "direction":"inbound","error_code":"30001","error_message":"Queue overflow","from":"+15551234567",
         "price":0.005,"price_unit":"USD","sid":"0a059168-ead0-41af-9d1f-343dae832527","status":"queued",
         "to":"+15557654321","messaging_service_sid":"b3877c40-da60-4998-90ad-b792e98472ms",
         "uri":"/api/laml/2010-04-01/Accounts/ea108133-d6b3-407c-9536-9fad8a929a6a/Messages/0a059168-ead0-41af-9d1f-343dae832527.json",
         "subresource_uris":{"media":"/api/laml/2010-04-01/Accounts/ea108133-d6b3-407c-9536-9fad8a929a6a/Messages/0a059168-ead0-41af-9d1f-343dae832527/Media.json"}}
        """;

    [Fact]
    public void DocumentedCreate_IsAcceptedWithSid()
    {
        using var json = JsonDocument.Parse(Created);
        var result = SignalWireSmsResponseMapper.Map("sw", json.RootElement, 201);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("sw");
        result.ProviderMessageId.Should().Be("0a059168-ead0-41af-9d1f-343dae832527");
        result.Status.Should().Be(SmsDeliveryStatus.Queued);
    }

    [Theory]
    [InlineData("queued", SmsDeliveryStatus.Queued)]
    [InlineData("initiated", SmsDeliveryStatus.Accepted)]
    [InlineData("sending", SmsDeliveryStatus.Sent)]
    [InlineData("sent", SmsDeliveryStatus.Sent)]
    [InlineData("delivered", SmsDeliveryStatus.Delivered)]
    public void DocumentedOutboundStatuses_AreAccepted(string status, SmsDeliveryStatus expected)
    {
        using var json = JsonDocument.Parse($$"""{"sid":"abc-123","status":"{{status}}"}""");
        var result = SignalWireSmsResponseMapper.Map("sw", json.RootElement, 201);
        result.Success.Should().BeTrue();
        result.Status.Should().Be(expected);
    }

    [Theory]
    [InlineData("failed", "30002", SmsDeliveryStatus.Failed, "30002")]
    [InlineData("undelivered", null, SmsDeliveryStatus.Undelivered, "undelivered")]
    public void TerminalFailures_ArePermanentWithSid(string status, string? errorCode, SmsDeliveryStatus expected, string code)
    {
        var errorJson = errorCode is null ? "null" : $"\"{errorCode}\"";
        using var json = JsonDocument.Parse($$"""{"sid":"abc-123","status":"{{status}}","error_code":{{errorJson}},"error_message":"private"}""");
        var result = SignalWireSmsResponseMapper.Map("sw", json.RootElement, 201);
        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().Be("abc-123");
        result.Status.Should().Be(expected);
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("private");
    }

    // 400 and 422 bodies carry code/message/more_info/status (synthetic examples; none is published).
    [Theory]
    [InlineData(400, """{"code":21211,"message":"private","more_info":"https://x","status":400}""", "21211")]
    [InlineData(422, """{"code":"21606","message":"private","status":422}""", "21606")]
    [InlineData(422, """{"code":"21210","status":422}""", "21210")]
    [InlineData(401, "Unauthorized", "401")]
    [InlineData(401, """{"message":"Please validate a phone number to access your account."}""", "401")]
    [InlineData(404, "{}", "404")]
    public void DocumentedRejections_ArePermanentWithCode(int httpStatus, string body, string code)
    {
        var result = Map(body, httpStatus);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("private");
    }

    [Theory]
    [InlineData("""{"sid":"abc"}""")]
    [InlineData("""{"sid":"abc","status":"accepted"}""")]
    [InlineData("""{"sid":"abc","status":"scheduled"}""")]
    public void CreatedWithUnknownOrMissingStatus_IsAccepted(string body)
    {
        var result = Map(body, 201);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("abc");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Fact]
    public void ThroughputRejection20429_IsTransientAndNotSent()
    {
        var result = Map("""{"code":20429,"message":"Too many requests","status":400}""", 400);
        result.ErrorCode.Should().Be("20429");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(201, "{}", false, true)]
    [InlineData(201, "[]", false, true)]
    [InlineData(201, """{"status":"queued"}""", false, true)]
    [InlineData(201, """{"sid":"bad sid","status":"queued"}""", false, true)]
    [InlineData(201, """{"sid":"abc","status":"received"}""", false, true)]
    [InlineData(400, """{"sid":"abc","status":"queued"}""", false, true)]
    [InlineData(301, "", false, true)]
    [InlineData(302, "", false, true)]
    [InlineData(408, "", true, true)]
    [InlineData(429, "", true, true)]
    [InlineData(500, "", true, true)]
    [InlineData(503, """{"sid":"abc","status":"queued"}""", true, true)]
    public void UnexpectedAndHttpFailures_PreserveAcceptanceUncertainty(int httpStatus, string body, bool transient, bool ambiguous)
    {
        var result = Map(body, httpStatus);
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    private static SmsSendResult Map(string body, int httpStatus)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            return SignalWireSmsResponseMapper.Map("sw", json.RootElement, httpStatus);
        }
        catch (JsonException)
        {
            return SignalWireSmsResponseMapper.Map("sw", default, httpStatus);
        }
    }
}
