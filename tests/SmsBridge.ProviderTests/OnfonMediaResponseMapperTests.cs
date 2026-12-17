using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.OnfonMedia;

namespace SmsBridge.ProviderTests;

public sealed class OnfonMediaResponseMapperTests
{
    internal const string Success = """
        {"ErrorCode":0,"ErrorDescription":"Success","Data":[{"MobileNumber":"254703012012","MessageId":"fc103131-5931-4530-ba8e-aa223c769536"}]}
        """;

    [Theory]
    [InlineData(Success, "fc103131-5931-4530-ba8e-aa223c769536")]
    [InlineData("""{"ErrorCode":"0","Data":[{"MessageId":12345678901234567890}]}""", "12345678901234567890")]
    public void Success_IsAcceptedWithTheMessageId(string body, string id)
    {
        var result = Map(body, 200);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be(id);
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    // A non-zero ErrorCode refuses the request, even with HTTP 200.
    [Theory]
    [InlineData("""{"ErrorCode":7,"ErrorDescription":"private 254703012012","Data":null}""", "7")]
    [InlineData("""{"ErrorCode":"-1","ErrorDescription":"private"}""", "-1")]
    [InlineData("""{"ErrorCode":104,"ErrorDescription":"private","Data":[]}""", "104")]
    public void NonZeroErrorCode_IsPermanentWithTheCode(string body, string code)
    {
        var result = Map(body, 200);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("private").And.NotContain("254703012012");
    }

    [Theory]
    [InlineData("""{"ErrorCode":0,"ErrorDescription":"Success","Data":[]}""")]
    [InlineData("""{"ErrorCode":0,"Data":[{"MobileNumber":"254703012012"}]}""")]
    [InlineData("""{"ErrorCode":0,"Data":[{"MessageId":"id with space"}]}""")]
    [InlineData("""{"ErrorCode":0,"Data":[{"MessageId":"a"},{"MessageId":"b"}]}""")]
    [InlineData("""{"Data":[{"MessageId":"a"}]}""")]
    [InlineData("""{"ErrorCode":"zero","Data":[{"MessageId":"a"}]}""")]
    [InlineData("""{"ErrorCode":0.5,"Data":[{"MessageId":"a"}]}""")]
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
    [InlineData(400, """{"ErrorCode":12,"ErrorDescription":"private"}""", "12", false, false)]
    [InlineData(401, "", "401", false, false)]
    [InlineData(404, "<html>private</html>", "404", false, false)]
    [InlineData(408, "", "408", true, true)]
    [InlineData(429, "", "429", true, true)]
    [InlineData(500, """{"ErrorCode":12}""", "12", true, true)]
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
        return OnfonMediaSmsResponseMapper.Map("onfon", root, status);
    }
}
