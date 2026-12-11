using SmsBridge.Abstractions;
using SmsBridge.Providers.Sendly;

namespace SmsBridge.ProviderTests;

public sealed class SendlyResponseMapperTests
{
    [Fact]
    public void DocumentedSuccess_ReturnsMessageIdAsAccepted()
    {
        var result = SendlySmsResponseMapper.FromResponse("sendly",
            """{"data":{"messageId":"clx1abc","status":"SUBMITTED"}}""");

        result.Success.Should().BeTrue();
        result.Provider.Should().Be("sendly");
        result.ProviderMessageId.Should().Be("clx1abc");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Fact]
    public void DocumentedRejection_UsesCodeWithoutProviderText()
    {
        var result = SendlySmsResponseMapper.FromResponse("sendly",
            """{"error":{"code":"SEND_FAILED","message":"private"}}""");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("SEND_FAILED");
        result.ErrorMessage.Should().NotContain("private");
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Fact]
    public void NullBody_IsAmbiguous()
    {
        var result = SendlySmsResponseMapper.FromResponse("sendly", null);

        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(400, """{"error":{"code":"VALIDATION_ERROR","message":"private"}}""", "VALIDATION_ERROR", false, false)]
    [InlineData(429, null, "429", true, false)]
    [InlineData(503, "private", "503", true, true)]
    public void HttpErrors_ClassifyRetryAndAmbiguity(int status, string? body, string code, bool transient, bool ambiguous)
    {
        var result = SendlySmsResponseMapper.FromHttpError("sendly", status, body);

        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("private");
    }
}
