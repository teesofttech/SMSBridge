using SmsBridge.Abstractions;
using SmsBridge.Providers.Mesaj;

namespace SmsBridge.ProviderTests;

public sealed class MesajResponseMapperTests
{
    [Theory]
    [InlineData("PENDING", SmsDeliveryStatus.Queued)]
    [InlineData("SENT", SmsDeliveryStatus.Sent)]
    [InlineData("DELIVERED", SmsDeliveryStatus.Delivered)]
    public void SwaggerResponse_MapsRecipientStatusAndReference(string status, SmsDeliveryStatus expected)
    {
        var result = Map($$"""[{"status":"{{status}}","reference":"sms-123"}]""");

        result.Success.Should().BeTrue();
        result.Status.Should().Be(expected);
        result.ProviderMessageId.Should().Be("sms-123");
    }

    [Theory]
    [InlineData("INVALID_MOBILE_NUMBERS", "INVALID_MOBILE_NUMBERS", false)]
    [InlineData("GATEWAY_ERROR", "GATEWAY_ERROR", true)]
    [InlineData("DUPLICATE", "DUPLICATE", true)]
    [InlineData("Sensitive provider text", "FAILED", true)]
    public void SwaggerResponse_MapsRecipientFailure(string error, string expectedCode, bool ambiguous)
    {
        var result = Map($$"""[{"status":"FAILED","reference":"sms-123","error":"{{error}}"}]""");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(expectedCode);
        result.ProviderMessageId.Should().Be("sms-123");
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("Sensitive provider text");
    }

    [Fact]
    public void OverviewResponse_MapsOneAcceptedRecipient()
    {
        var result = Map("""{"status":"success","message_id":"sms-123","accepted":1,"rejected":0}""");

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("sms-123");
    }

    [Fact]
    public void OverviewResponse_RejectsOneRecipientDespiteEnvelopeSuccess()
    {
        var result = Map("""{"status":"success","message_id":"sms-123","accepted":0,"rejected":1}""");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("recipient_rejected");
        result.ProviderMessageId.Should().Be("sms-123");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData("not JSON")]
    [InlineData("[]")]
    [InlineData("""[{"status":"PENDING"},{"status":"FAILED"}]""")]
    [InlineData("""[{"status":"PENDING"}]""")]
    [InlineData("""{"status":"success","accepted":1}""")]
    [InlineData("""{"status":"success","accepted":1,"rejected":1}""")]
    [InlineData("""{"status":"success","accepted":0,"rejected":0}""")]
    [InlineData("""{"status":"success","accepted":1,"rejected":"0"}""")]
    public void UnclearAcknowledgement_SuppressesFailover(string body)
    {
        var result = Map(body);

        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    private static SmsSendResult Map(string body) => MesajSmsResponseMapper.FromResponse("mesaj", body);
}
