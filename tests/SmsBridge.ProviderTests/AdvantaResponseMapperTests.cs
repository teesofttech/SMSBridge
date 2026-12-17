using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.Advanta;

namespace SmsBridge.ProviderTests;

public sealed class AdvantaResponseMapperTests
{
    internal const string Success = """
        {"responses":[{"response-code":200,"response-description":"Success","mobile":254700000000,"messageid":"1234567890","networkid":1}]}
        """;

    [Theory]
    [InlineData(Success, "1234567890")]
    // The docs describe messageid as an integer for this API.
    [InlineData("""{"responses":[{"response-code":200,"response-description":"Success","messageid":98765432101234567890}]}""", "98765432101234567890")]
    [InlineData("""{"responses":[{"response-code":"200","messageid":"abc-123"}]}""", "abc-123")]
    public void Success_IsAcceptedWithTheMessageId(string body, string id)
    {
        var result = Map(body, 200);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be(id);
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    // A recipient refused inside an HTTP 200 response is a permanent failure with its code.
    [Theory]
    [InlineData("""{"responses":[{"response-code":1003,"response-description":"Invalid mobile number","mobile":"0000"}]}""", "1003")]
    [InlineData("""{"responses":[{"response-code":1001,"response-description":"Invalid sender id"}]}""", "1001")]
    [InlineData("""{"responses":[{"response-code":1004,"response-description":"Low bulk credits"}]}""", "1004")]
    // A request-wide refusal is a top-level object without "responses".
    [InlineData("""{"response-code":1006,"response-description":"Invalid credentials"}""", "1006")]
    [InlineData("""{"response-code":4091,"response-description":"No Partner ID is Set"}""", "4091")]
    [InlineData("""{"response-code":4092,"response-description":"No API KEY Provided"}""", "4092")]
    [InlineData("""{"response-code":"1002","response-description":"Network not allowed"}""", "1002")]
    // A request-wide code still applies when "responses" is empty or null.
    [InlineData("""{"responses":[],"response-code":1006,"response-description":"Invalid credentials"}""", "1006")]
    [InlineData("""{"responses":null,"response-code":1006,"response-description":"Invalid credentials"}""", "1006")]
    public void DocumentedRefusals_ArePermanentWithTheirCode(string body, string code)
    {
        var result = Map(body, 200);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("Invalid").And.NotContain("0000");
    }

    // 1005 and 1007 "Failed. System error" and 4090 "Internal Error. Try again after 5 minutes"
    // do not say whether the message was queued.
    [Theory]
    [InlineData("""{"responses":[{"response-code":1005,"response-description":"Failed. System error"}]}""", "1005")]
    [InlineData("""{"response-code":1007,"response-description":"Failed. System error"}""", "1007")]
    [InlineData("""{"response-code":4090,"response-description":"Internal Error. Try again after 5 minutes"}""", "4090")]
    public void SystemErrors_AreTransientAndUncertain(string body, string code)
    {
        var result = Map(body, 200);
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData("""{"responses":[{"response-code":200,"response-description":"Success"}]}""")]
    [InlineData("""{"responses":[{"response-code":200,"messageid":"id with space"}]}""")]
    [InlineData("""{"responses":[]}""")]
    [InlineData("""{"responses":[{"response-code":200,"messageid":"1"},{"response-code":200,"messageid":"2"}]}""")]
    [InlineData("""{"responses":{"response-code":200}}""")]
    [InlineData("""{"response-code":200,"credit":"545.00"}""")]
    [InlineData("""{"responses":[{"response-code":"two hundred"}]}""")]
    [InlineData("{}")]
    [InlineData("")]
    public void UnconfirmedSuccess_IsUncertainAndNotTransient(string body)
    {
        var result = Map(body, 200);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().BeNull();
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(400, """{"response-code":1006,"response-description":"Invalid credentials"}""", "1006", false, false)]
    [InlineData(401, "", "401", false, false)]
    [InlineData(404, "<html>private</html>", "404", false, false)]
    [InlineData(408, "", "408", true, true)]
    [InlineData(429, "", "429", true, true)]
    [InlineData(500, """{"response-code":1006}""", "1006", true, true)]
    [InlineData(503, "<html>private</html>", "503", true, true)]
    [InlineData(302, "", "302", false, true)]
    public void HttpFailures_FollowTheConventions(int status, string body, string code, bool transient, bool ambiguous)
    {
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    private static SmsSendResult Map(string body, int status)
    {
        JsonElement root = default;
        try { root = JsonDocument.Parse(body).RootElement; } catch (JsonException) { }
        return AdvantaSmsResponseMapper.Map("advanta", root, status);
    }
}
