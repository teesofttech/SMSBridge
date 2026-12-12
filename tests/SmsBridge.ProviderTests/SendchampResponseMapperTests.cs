using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.Sendchamp;

namespace SmsBridge.ProviderTests;

public sealed class SendchampResponseMapperTests
{
    // Sendchamp "Send SMS" 200 example, checked 12 December 2026.
    internal const string Processing = """
        {"code":200,"data":{"id":"MN-SMS-ad51fcd1-8257-4fc5-b6df-11cf2ddcdfac","phone_number":"2348134844186",
         "reference":"MN-SMS-ad51fcd1-8257-4fc5-b6df-11cf2ddcdfac","status":"processing"},
         "errors":null,"message":"processing","status":"success"}
        """;

    [Fact]
    public void DocumentedSuccess_IsAcceptedWithDataId()
    {
        var result = Map(Processing, 200);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("champ");
        result.ProviderMessageId.Should().Be("MN-SMS-ad51fcd1-8257-4fc5-b6df-11cf2ddcdfac");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Theory]
    [InlineData("processing", SmsDeliveryStatus.Accepted)]
    [InlineData("PENDING", SmsDeliveryStatus.Accepted)]
    [InlineData("SENT", SmsDeliveryStatus.Sent)]
    [InlineData("DELIVERED", SmsDeliveryStatus.Delivered)]
    public void SubmissionStatuses_MapToDeliveryStatus(string status, SmsDeliveryStatus expected)
    {
        var result = Map($$$"""{"status":"success","data":{"id":"MN-SMS-1","status":"{{{status}}}"}}""", 200);
        result.Success.Should().BeTrue();
        result.Status.Should().Be(expected);
    }

    [Fact]
    public void SingleItemDataArray_IsAccepted()
    {
        var result = Map("""{"status":"success","data":[{"id":"MN-SMS-1","status":"processing"}]}""", 200);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("MN-SMS-1");
    }

    // Documented SMS statuses that mean the message will not be delivered.
    [Theory]
    [InlineData("FAILED")] [InlineData("LOW FUNDS")] [InlineData("REJECTED")] [InlineData("EXPIRED")]
    public void TerminalStatuses_ArePermanentWithId(string status)
    {
        var result = Map($$$"""{"status":"success","data":{"id":"MN-SMS-1","status":"{{{status}}}"}}""", 200);
        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().Be("MN-SMS-1");
        result.ErrorCode.Should().Be(status);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(400, """{"code":400,"data":null,"errors":"Message required","message":"Message required","status":"failed"}""", "400")]
    [InlineData(401, "{}", "401")]
    [InlineData(403, """{"code":403,"error":" insufficient funds","status":"error"}""", "403")]
    [InlineData(404, "{}", "404")]
    [InlineData(405, "{}", "405")]
    public void DocumentedClientErrors_ArePermanent(int httpStatus, string body, string code)
    {
        var result = Map(body, httpStatus);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("Message required");
    }

    [Fact]
    public void DocumentedMalformedInsufficientFundsBody_IsStillPermanent()
    {
        // The documented 403 example is not valid JSON (missing comma).
        var result = SendchampSmsResponseMapper.Map("champ", default, 403);
        result.ErrorCode.Should().Be("403");
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Fact]
    public void RateLimit429_IsTransientAndNotSent()
    {
        // Documented: "You have maxed your number of API calls for the provided time window."
        var result = Map("{}", 429);
        result.ErrorCode.Should().Be("429");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(200, "{}", false, true)]
    [InlineData(200, "[]", false, true)]
    [InlineData(200, """{"status":"success","data":{}}""", false, true)]
    [InlineData(200, """{"status":"success","data":{"id":"bad id"}}""", false, true)]
    [InlineData(200, """{"status":"failed","data":{"id":"MN-SMS-1"}}""", false, true)]
    [InlineData(200, """{"status":"success","data":[{"id":"a"},{"id":"b"}]}""", false, true)]
    [InlineData(400, """{"status":"success","data":{"id":"MN-SMS-1"}}""", false, true)]
    [InlineData(302, "{}", false, true)]
    [InlineData(301, "{}", false, true)]
    [InlineData(408, "{}", true, true)]
    [InlineData(500, "{}", true, true)]
    [InlineData(504, "{}", true, true)]
    public void UnexpectedAndHttpFailures_PreserveAcceptanceUncertainty(int httpStatus, string body, bool transient, bool ambiguous)
    {
        var result = Map(body, httpStatus);
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    private static SmsSendResult Map(string body, int httpStatus)
    {
        using var json = JsonDocument.Parse(body);
        return SendchampSmsResponseMapper.Map("champ", json.RootElement, httpStatus);
    }
}
