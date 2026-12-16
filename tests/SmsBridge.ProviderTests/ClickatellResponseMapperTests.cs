using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.Clickatell;

namespace SmsBridge.ProviderTests;

public sealed class ClickatellResponseMapperTests
{
    // One API POST /v1/message 202 response shape (OmniMessageListResponse), checked 16 December 2026.
    internal const string Accepted = """
        {"messages":[{"apiMessageId":"1d2f3a4b5c6d7e8f9a0b1c2d3e4f5a6b","accepted":true,"to":"27821234567",
         "clientMessageId":null}],"error":null}
        """;

    [Fact]
    public void DocumentedAcceptance_IsAcceptedWithApiMessageId()
    {
        var result = Map(Accepted, 202);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("clickatell");
        result.ProviderMessageId.Should().Be("1d2f3a4b5c6d7e8f9a0b1c2d3e4f5a6b");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // Documented message-level errors: 20 balance (402), 23 parameter, 25 invalid recipient,
    // 26 opted out, 45 FROM number not related to the integration (400).
    [Theory]
    [InlineData(402, 20)]
    [InlineData(400, 23)]
    [InlineData(400, 25)]
    [InlineData(400, 26)]
    [InlineData(400, 45)]
    public void MessageLevelErrors_ArePermanentWithClickatellCode(int status, int code)
    {
        var body = $$$"""{"messages":[{"accepted":false,"to":"27821234567","error":{"code":{{{code}}},"description":"private"}}],"error":null}""";
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code.ToString());
        result.ErrorMessage.Should().NotContain("private");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // Documented global errors: 1 invalid key (401), 2 account inactive, 7 IP not approved (401), 21 malformed payload.
    [Theory]
    [InlineData(401, 1)]
    [InlineData(400, 2)]
    [InlineData(401, 7)]
    [InlineData(400, 21)]
    public void GlobalErrors_ArePermanentWithClickatellCode(int status, int code)
    {
        var result = Map($$$"""{"messages":[],"error":{"code":{{{code}}},"description":"private"}}""", status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code.ToString());
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // Error 43 "Rate limit" is a documented refusal, so failover is safe.
    [Theory]
    [InlineData("""{"error":{"code":43,"description":"Rate limit"}}""")]
    [InlineData("""{"messages":[{"accepted":false,"error":{"code":43,"description":"Rate limit"}}]}""")]
    public void RateLimit_IsTransientAndNotAccepted(string body)
    {
        var result = Map(body, 400);
        result.ErrorCode.Should().Be("43");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // Errors 18 and 19 are documented internal errors; the request may have been processed.
    [Theory]
    [InlineData(500, """{"error":{"code":18,"description":"Internal error"}}""", "18")]
    [InlineData(503, """{"error":{"code":19,"description":"Internal error, please retry"}}""", "19")]
    [InlineData(503, "<html>private</html>", "503")]
    [InlineData(408, "", "408")]
    [InlineData(429, "", "429")]
    public void ServerErrors_AreTransientAndUncertain(int status, string body, string code)
    {
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(202, """{"messages":[{"accepted":true,"to":"27821234567"}]}""")]
    [InlineData(202, """{"messages":[{"apiMessageId":"bad id!","accepted":true}]}""")]
    [InlineData(202, """{"messages":[{"apiMessageId":"abc","accepted":true},{"apiMessageId":"def","accepted":true}]}""")]
    [InlineData(202, "not json")]
    [InlineData(302, "")]
    public void UnconfirmedOrRedirected_IsUncertainAndNotTransient(int status, string body)
    {
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    // "accepted" indicates whether the message passed API validation.
    [Fact]
    public void ExplicitlyNotAcceptedWithoutCode_IsPermanent()
    {
        var result = Map("""{"messages":[{"accepted":false,"to":"27821234567"}]}""", 202);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("202");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(404, "")]
    [InlineData(400, "not json")]
    public void UnexplainedClientErrors_ArePermanentWithHttpCode(int status, string body)
    {
        var result = Map(body, status);
        result.ErrorCode.Should().Be(status.ToString());
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.IsTransientFailure.Should().BeFalse();
    }

    private static SmsSendResult Map(string body, int status)
    {
        JsonElement root = default;
        try { root = JsonDocument.Parse(body).RootElement; } catch (JsonException) { }
        return ClickatellSmsResponseMapper.Map("clickatell", root, status);
    }
}
