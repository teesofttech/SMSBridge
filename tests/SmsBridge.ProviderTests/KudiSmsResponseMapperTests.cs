using SmsBridge.Providers.KudiSms;

namespace SmsBridge.ProviderTests;

public sealed class KudiSmsResponseMapperTests
{
    private const string Recipient = "2348012345678";

    [Theory]
    [InlineData("100", false)]
    [InlineData("104", false)]
    [InlineData("107", false)]
    [InlineData("188", false)]
    [InlineData("187", true)]
    [InlineData("401", true)]
    [InlineData("999", true)]
    public void ProviderErrorWithHttpSuccess_KeepsCodeWithoutEchoingDescription(string code, bool ambiguous)
    {
        var result = Map(200, $$"""{"status":"error","error_code":"{{code}}","msg":"Sensitive provider text"}""");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.ErrorMessage.Should().NotContain("Sensitive provider text");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    [Theory]
    [InlineData("not JSON")]
    [InlineData("[]")]
    [InlineData("""{"status":"success","error_code":"000"}""")]
    [InlineData("""{"status":"success","error_code":"000","data":["2348012345678|sms-123"]}""")]
    [InlineData("""{"status":"success","error_code":"000","data":"2348098765432|sms-123"}""")]
    [InlineData("""{"status":"success","error_code":"000","data":"2348012345678|"}""")]
    [InlineData("""{"status":"success","error_code":"000","data":"2348012345678|sms-123|other"}""")]
    [InlineData("""{"status":"error","error_code":"000","data":"2348012345678|sms-123"}""")]
    public void UnexpectedAcknowledgement_IsAmbiguousFailure(string body)
    {
        var result = Map(200, body);

        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().BeNull();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(401, """{"error_code":"100"}""", "100", false, false)]
    [InlineData(408, "not JSON", "408", true, true)]
    [InlineData(429, "{}", "429", true, false)]
    [InlineData(503, """{"error_code":"401"}""", "401", true, true)]
    public void HttpFailure_PreservesProviderCodeAndRetrySemantics(
        int status, string body, string code, bool transient, bool ambiguous)
    {
        var result = Map(status, body);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    private static SmsBridge.Abstractions.SmsSendResult Map(int status, string body) =>
        KudiSmsResponseMapper.FromResponse("kudisms", Recipient, status, body);
}
