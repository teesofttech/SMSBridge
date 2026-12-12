using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.MultiTexter;

namespace SmsBridge.ProviderTests;

public sealed class MultiTexterResponseMapperTests
{
    // MultiTexter Postman "Send SMS" success example, checked 12 December 2026.
    internal const string Accepted = """
        {"status":1,"msgid":"msg_61260671ab383","units":2,"balance":"172536.00","msg":"Message has been sent successfully"}
        """;

    [Fact]
    public void DocumentedSuccess_IsAcceptedWithMsgId()
    {
        using var json = JsonDocument.Parse(Accepted);
        var result = MultiTexterSmsResponseMapper.Map("mt", json.RootElement, 200);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("mt");
        result.ProviderMessageId.Should().Be("msg_61260671ab383");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Fact]
    public void NumericStringStatus_IsAccepted()
    {
        using var json = JsonDocument.Parse("""{"status":"1","msgid":"msg_1"}""");
        MultiTexterSmsResponseMapper.Map("mt", json.RootElement, 200).Success.Should().BeTrue();
    }

    // MultiTexter reports errors with HTTP 200 and a negative status (documented: -2 and -6).
    [Theory]
    [InlineData("""{"msg":"Invalid Email or Password private","status":-2}""", "-2")]
    [InlineData("""{"status":-6,"msg":"The Recipient is Invalid or Empty private"}""", "-6")]
    [InlineData("""{"status":-9,"msg":"private"}""", "-9")]
    [InlineData("""{"status":"-3","msg":"private"}""", "-3")]
    public void NegativeStatus_IsPermanentRejection(string body, string code)
    {
        using var json = JsonDocument.Parse(body);
        var result = MultiTexterSmsResponseMapper.Map("mt", json.RootElement, 200);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("private");
    }

    [Theory]
    [InlineData(200, "{}", false, true)]
    [InlineData(200, "[]", false, true)]
    [InlineData(200, """{"status":1}""", false, true)]
    [InlineData(200, """{"status":1,"msgid":"bad id"}""", false, true)]
    [InlineData(200, """{"status":0,"msgid":"msg_1"}""", false, true)]
    [InlineData(200, """{"status":2,"msgid":"msg_1"}""", false, true)]
    [InlineData(200, """{"status":-2,"msgid":"msg_1"}""", false, true)]
    [InlineData(200, """{"status":true,"msgid":"msg_1"}""", false, true)]
    [InlineData(401, "{}", false, false)]
    [InlineData(404, "{}", false, false)]
    [InlineData(302, "{}", false, true)]
    [InlineData(301, "{}", false, true)]
    [InlineData(408, "{}", true, true)]
    [InlineData(429, "{}", true, true)]
    [InlineData(503, "{}", true, true)]
    [InlineData(500, """{"status":1,"msgid":"msg_1"}""", true, true)]
    public void UnexpectedAndHttpFailures_PreserveAcceptanceUncertainty(int httpStatus, string body, bool transient, bool ambiguous)
    {
        using var json = JsonDocument.Parse(body);
        var result = MultiTexterSmsResponseMapper.Map("mt", json.RootElement, httpStatus);
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }
}
