using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.Telesign;

namespace SmsBridge.ProviderTests;

public sealed class TelesignResponseMapperTests
{
    // Telesign "Send an SMS message" 200 example, verbatim (including its malformed date), checked 12 December 2026.
    internal const string InProgress = """
        {"reference_id":"0123456789ABCDEF0123456789ABCDEF",
         "status":{"code":290,"description":"Message in progress","updated_on":"2022-31-03T14:51:28.709526Z"}}
        """;

    [Fact]
    public void DocumentedSuccess_IsAcceptedWithReferenceId()
    {
        var result = Map(InProgress, 200);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("ts");
        result.ProviderMessageId.Should().Be("0123456789ABCDEF0123456789ABCDEF");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Theory]
    [InlineData(290, SmsDeliveryStatus.Accepted)]
    [InlineData(292, SmsDeliveryStatus.Queued)]
    [InlineData(295, SmsDeliveryStatus.Accepted)]
    [InlineData(203, SmsDeliveryStatus.Sent)]
    [InlineData(200, SmsDeliveryStatus.Delivered)]
    public void InProgressAndDeliveredCodes_AreAccepted(int code, SmsDeliveryStatus expected)
    {
        var result = Map(Body(code), 200);
        result.Success.Should().BeTrue();
        result.Status.Should().Be(expected);
    }

    [Theory]
    [InlineData(211, false)] [InlineData(220, false)] [InlineData(237, false)] [InlineData(502, false)]
    [InlineData(504, false)] [InlineData(507, false)] [InlineData(521, false)]
    [InlineData(210, true)] [InlineData(503, true)] [InlineData(505, true)]
    public void FinalTransactionFailures_AreNotSentAndKeepReference(int code, bool transient)
    {
        var result = Map(Body(code), 200);
        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().Be("REF123");
        result.ErrorCode.Should().Be(code.ToString(System.Globalization.CultureInfo.InvariantCulture));
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // Documented 400/401/429 examples carry a reference_id and status.code; they are not acceptance.
    [Theory]
    [InlineData(400, 12000)] [InlineData(400, 11000)] [InlineData(400, 11017)]
    [InlineData(401, 10022)] [InlineData(401, 10008)] [InlineData(401, 10033)]
    [InlineData(429, 10020)]
    public void DocumentedRejections_ArePermanentWithCode(int httpStatus, int code)
    {
        var result = Map(Body(code, "private"), httpStatus);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code.ToString(System.Globalization.CultureInfo.InvariantCulture));
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("private");
    }

    [Theory]
    [InlineData(250)] [InlineData(251)] [InlineData(599)] [InlineData(296)]
    public void UnconfirmedCodes_AreUncertainButKeepReference(int code)
    {
        var result = Map(Body(code), 200);
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
        result.ProviderMessageId.Should().Be("REF123");
    }

    [Fact]
    public void RejectionReference_IsNotReportedAsAMessageId()
    {
        Map(Body(11001), 400).ProviderMessageId.Should().BeNull();
        Map(Body(10019), 429).ProviderMessageId.Should().BeNull();
    }

    [Fact]
    public void RateLimit10019_IsTransientAndNotSent()
    {
        var result = Map(Body(10019), 429);
        result.ErrorCode.Should().Be("10019");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Fact]
    public void SystemUnavailable10000_IsTransientAndUncertain()
    {
        var result = Map(Body(10000), 500);
        result.ErrorCode.Should().Be("10000");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(200, "{}", false, true)]
    [InlineData(200, "[]", false, true)]
    [InlineData(200, """{"status":{"code":290}}""", false, true)]
    [InlineData(200, """{"reference_id":"bad ref","status":{"code":290}}""", false, true)]
    [InlineData(200, """{"reference_id":"REF123","status":{"code":250}}""", false, true)]
    [InlineData(200, """{"reference_id":"REF123","status":{"code":"290"}}""", false, true)]
    [InlineData(401, "{}", false, false)]
    [InlineData(404, "{}", false, false)]
    [InlineData(302, "{}", false, true)]
    [InlineData(301, "{}", false, true)]
    [InlineData(408, "{}", true, true)]
    [InlineData(429, "{}", true, true)]
    [InlineData(503, "{}", true, true)]
    public void UnexpectedAndHttpFailures_PreserveAcceptanceUncertainty(int httpStatus, string body, bool transient, bool ambiguous)
    {
        var result = Map(body, httpStatus);
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    private static string Body(int code, string description = "fixture") =>
        $$$"""{"reference_id":"REF123","status":{"code":{{{code}}},"description":"{{{description}}}","updated_on":"2026-12-12T10:00:00Z"}}""";

    private static SmsSendResult Map(string body, int httpStatus)
    {
        using var json = JsonDocument.Parse(body);
        return TelesignSmsResponseMapper.Map("ts", json.RootElement, httpStatus);
    }
}
