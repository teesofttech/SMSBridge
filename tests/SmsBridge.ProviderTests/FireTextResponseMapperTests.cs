using SmsBridge.Abstractions;
using SmsBridge.Providers.FireText;

namespace SmsBridge.ProviderTests;

public sealed class FireTextResponseMapperTests
{
    // FireText sendsms documentation example ("<status>:<credits> <description>"), checked 12 December 2026.
    internal const string Queued = "0:1 SMS successfully queued";

    [Fact]
    public void DocumentedSuccess_UsesXMessageHeaderAsId()
    {
        var result = FireTextSmsResponseMapper.Map("fire", 200, Queued, "msg-123ABC");
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("fire");
        result.ProviderMessageId.Should().Be("msg-123ABC");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Fact]
    public void QueuedWithoutIdentifier_IsStillAccepted()
    {
        // The body states the message was queued; the identifier header is supplementary.
        var result = FireTextSmsResponseMapper.Map("fire", 200, "0:2 SMS successfully queued", null);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().BeNull();
    }

    [Theory]
    [InlineData("1:0 Authentication error", "1")]
    [InlineData("2:0 Destination number(s) error", "2")]
    [InlineData("3:0 From error", "3")]
    [InlineData("4:0 Group not recognised", "4")]
    [InlineData("5:0 Message error", "5")]
    [InlineData("6:0 Send time error", "6")]
    [InlineData("7:0 Insufficient credit", "7")]
    [InlineData("8:0 Invalid delivery receipt URL", "8")]
    [InlineData("9:0 Sub-account error", "9")]
    [InlineData("10:0 Repeat expiry/interval error", "10")]
    [InlineData("11:0 Repeat expiry error", "11")]
    [InlineData("12:0 Message loop detected", "12")]
    public void DocumentedErrorStatuses_ArePermanent(string body, string code)
    {
        var result = FireTextSmsResponseMapper.Map("fire", 200, body, null);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain(body);
    }

    [Theory]
    [InlineData(200, "", null, false, true)]
    [InlineData(200, "<html>private</html>", null, false, true)]
    [InlineData(200, "13:0 Unknown", null, false, true)]
    [InlineData(200, "0 SMS successfully queued", null, false, true)]
    [InlineData(200, "2:0 Destination error", "msg-1", false, true)]
    [InlineData(200, Queued, "bad id", false, true)]
    [InlineData(401, "", null, false, false)]
    [InlineData(404, "", null, false, false)]
    [InlineData(302, "", null, false, true)]
    [InlineData(301, "", null, false, true)]
    [InlineData(408, "", null, true, true)]
    [InlineData(429, "", null, true, true)]
    [InlineData(503, "", null, true, true)]
    [InlineData(500, Queued, "msg-1", true, true)]
    public void UnexpectedAndHttpFailures_PreserveAcceptanceUncertainty(
        int httpStatus, string body, string? header, bool transient, bool ambiguous)
    {
        var result = FireTextSmsResponseMapper.Map("fire", httpStatus, body, header);
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }
}
