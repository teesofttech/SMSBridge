using SmsBridge.Abstractions;
using SmsBridge.Providers.Voicebip;

namespace SmsBridge.ProviderTests;

public sealed class VoicebipResponseMapperTests
{
    [Theory]
    [InlineData("sent", SmsDeliveryStatus.Sent)]
    [InlineData("delivered", SmsDeliveryStatus.Delivered)]
    public void AcceptedResponse_MapsStatusAndMessageId(string status, SmsDeliveryStatus expectedStatus)
    {
        var result = Map($$"""{"status":"{{status}}","message_id":"msg-example"}""");

        result.Success.Should().BeTrue();
        result.Status.Should().Be(expectedStatus);
        result.ProviderMessageId.Should().Be("msg-example");
    }

    [Fact]
    public void QueuedResponse_AcceptsAnOmittedOptionalMessageId()
    {
        var result = Map("""{"status":"queued"}""");

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Queued);
        result.ProviderMessageId.Should().BeNull();
    }

    [Fact]
    public void FailedResponse_RetainsTheMessageIdAndSuppressesFailover()
    {
        var result = Map("""{"status":"failed","message_id":"msg-example"}""");

        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().Be("msg-example");
        result.ErrorCode.Should().Be("MESSAGE_FAILED");
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData("not JSON")]
    [InlineData("[]")]
    [InlineData("""{"message_id":"msg-example"}""")]
    [InlineData("""{"status":"unknown","message_id":"msg-example"}""")]
    public void UnexpectedAcknowledgement_IsAmbiguousFailure(string body)
    {
        var result = Map(body);

        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(401, """{"error_code":"UNAUTHENTICATED"}""", "UNAUTHENTICATED", false, false)]
    [InlineData(409, """{"error_code":"CHANNEL_MISMATCH"}""", "CHANNEL_MISMATCH", false, false)]
    [InlineData(408, "not JSON", "408", true, true)]
    [InlineData(429, """{"error_code":"RATE_LIMITED"}""", "RATE_LIMITED", true, false)]
    [InlineData(502, """{"error_code":"MESSAGE_FAILED"}""", "MESSAGE_FAILED", true, true)]
    [InlineData(503, """{"error_code":"Sensitive provider text"}""", "503", true, true)]
    public void HttpFailure_MapsKnownCodesAndPreservesFailoverSemantics(
        int status, string body, string code, bool transient, bool ambiguous)
    {
        var result = VoicebipSmsResponseMapper.FromHttpError("voicebip", status, body);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    private static SmsSendResult Map(string body) => VoicebipSmsResponseMapper.FromResponse("voicebip", body);
}
