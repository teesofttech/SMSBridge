using SmsBridge.Abstractions;
using SmsBridge.Providers.Gupshup;

namespace SmsBridge.ProviderTests;

public sealed class GupshupResponseMapperTests
{
    [Theory]
    [InlineData("Success")]
    [InlineData("success")]
    [InlineData("SUCCESS")]
    public void Success_UsesTheResponseIdAsTheMessageId(string status)
    {
        var result = GupshupSmsResponseMapper.FromResponse("gupshup",
            $$"""{ "response": { "status": "{{status}}", "id": "3869883567851245362-185737" } }""");

        result.Success.Should().BeTrue();
        result.Provider.Should().Be("gupshup");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("3869883567851245362-185737");
    }

    [Fact]
    public void Success_AcceptsANumericIdWithoutLosingPrecision()
    {
        var result = GupshupSmsResponseMapper.FromResponse("gupshup",
            """{"response":{"status":"success","id":9007199254740993}}""");

        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("9007199254740993");
    }

    [Theory]
    [InlineData("""{"response":{"id":"105","details":"Sensitive provider text","status":"error"}}""", "105")]
    [InlineData("""{"response":{"id":"175","details":"Sensitive provider text","status":"Error"}}""", "175")]
    [InlineData("""{"response":{"details":"Sensitive provider text","status":"error"}}""", "error")]
    [InlineData("""{"response":{"id":"not-a-code","status":"error"}}""", "error")]
    public void Error_IsNonTransientRejectionWithoutProviderText(string body, string expectedCode)
    {
        var result = GupshupSmsResponseMapper.FromResponse("gupshup", body);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(expectedCode);
        result.ErrorMessage.Should().Be("Gupshup rejected the message.");
        result.ProviderMessageId.Should().BeNull();
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(400, false, false)]
    [InlineData(401, false, false)]
    [InlineData(404, false, false)]
    [InlineData(408, true, true)]
    [InlineData(429, true, false)]
    [InlineData(500, true, true)]
    [InlineData(503, true, true)]
    public void HttpError_DoesNotIncludeProviderPayload(int status, bool transient, bool ambiguous)
    {
        var result = GupshupSmsResponseMapper.FromHttpError("gupshup", status);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(status.ToString());
        result.ErrorMessage.Should().Be($"Gupshup returned HTTP {status}.");
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    [Theory]
    [InlineData("not JSON")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"response":null}""")]
    [InlineData("""{"response":[]}""")]
    [InlineData("""{"status":"success","id":"123"}""")]
    [InlineData("""{"response":{"status":"success"}}""")]
    [InlineData("""{"response":{"status":"success","id":""}}""")]
    [InlineData("""{"response":{"status":"success","id":" "}}""")]
    [InlineData("""{"response":{"status":"success","id":null}}""")]
    [InlineData("""{"response":{"status":"pending","id":"123"}}""")]
    [InlineData("""{"response":{"id":"123"}}""")]
    public void UnexpectedAcknowledgement_IsAmbiguousFailure(string body)
    {
        var result = GupshupSmsResponseMapper.FromResponse("gupshup", body);

        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().BeNull();
        result.MayHaveBeenAccepted.Should().BeTrue();
        result.ErrorMessage.Should().Be("Gupshup returned a malformed or unexpected success response.");
    }
}
