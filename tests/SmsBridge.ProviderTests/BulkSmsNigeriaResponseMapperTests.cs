using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.BulkSmsNigeria;

namespace SmsBridge.ProviderTests;

public sealed class BulkSmsNigeriaResponseMapperTests
{
    // Shape of the BulkSMSNigeria API v2 success example, checked 12 December 2026.
    internal const string Accepted = """
        {"status":"success","code":"BSNG-0000","message":"Message sent successfully",
         "data":{"message_id":"9b2f6c1e-4d3a-4f7e-8a1b-2c3d4e5f6a7b","cost":5.00,"currency":"NGN",
                 "recipients_count":1,"gateway_used":"direct-refund","unicode":false,"page_count":1}}
        """;

    [Fact]
    public void DocumentedSuccess_IsAcceptedWithMessageId()
    {
        using var json = JsonDocument.Parse(Accepted);
        var result = BulkSmsNigeriaSmsResponseMapper.Map("bsng", json.RootElement, 200);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("bsng");
        result.ProviderMessageId.Should().Be("9b2f6c1e-4d3a-4f7e-8a1b-2c3d4e5f6a7b");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Fact]
    public void CodeExampleSuccessShape_UsesDataId()
    {
        // The code-examples page shows data.id without a code field.
        using var json = JsonDocument.Parse("""{"status":"success","message":"SMS sent","data":{"id":"MSG123456","units":1}}""");
        var result = BulkSmsNigeriaSmsResponseMapper.Map("bsng", json.RootElement, 200);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("MSG123456");
    }

    // Documented error envelopes: none send the message or charge the wallet.
    [Theory]
    [InlineData(422, "BSNG-2002")]
    [InlineData(422, "BSNG-2013")]
    [InlineData(403, "BSNG-2011")]
    [InlineData(402, "BSNG-3000")]
    [InlineData(401, "BSNG-1000")]
    [InlineData(400, "BSNG-4002")]
    public void DocumentedErrors_ArePermanentWithProviderCode(int httpStatus, string code)
    {
        using var json = JsonDocument.Parse($$$"""
            {"status":"error","code":"{{{code}}}","error":{"message":"private body","code":"{{{code}}}","description":"private"}}
            """);
        var result = BulkSmsNigeriaSmsResponseMapper.Map("bsng", json.RootElement, httpStatus);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("private");
    }

    [Fact]
    public void DuplicateRejection_IsPossiblyAcceptedSoFailoverCannotResend()
    {
        using var json = JsonDocument.Parse("""{"status":"error","code":"BSNG-2012","error":{"description":"Duplicate message"}}""");
        var result = BulkSmsNigeriaSmsResponseMapper.Map("bsng", json.RootElement, 409);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("BSNG-2012");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Fact]
    public void NestedErrorCode_IsUsedWhenTopLevelCodeIsNotAProviderCode()
    {
        using var json = JsonDocument.Parse("""{"status":"error","code":"422","error":{"code":"BSNG-2002"}}""");
        var result = BulkSmsNigeriaSmsResponseMapper.Map("bsng", json.RootElement, 422);
        result.ErrorCode.Should().Be("BSNG-2002");
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Fact]
    public void DocumentedRateLimitEnvelope_IsTransientAndNotSent()
    {
        using var json = JsonDocument.Parse("""{"status":"error","code":"BSNG-4003","message":"Rate limit exceeded"}""");
        var result = BulkSmsNigeriaSmsResponseMapper.Map("bsng", json.RootElement, 429);
        result.ErrorCode.Should().Be("BSNG-4003");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(500, "BSNG-4000")]
    [InlineData(503, "BSNG-4001")]
    [InlineData(500, "BSNG-5000")]
    [InlineData(503, "BSNG-5001")]
    public void ServerErrorEnvelopes_AreTransientAndUncertain(int httpStatus, string code)
    {
        using var json = JsonDocument.Parse($$$"""{"status":"error","code":"{{{code}}}"}""");
        var result = BulkSmsNigeriaSmsResponseMapper.Map("bsng", json.RootElement, httpStatus);
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    // Synthetic envelopes for undocumented or contradictory acknowledgements.
    [Theory]
    [InlineData(200, "{}", false, true)]
    [InlineData(200, "[]", false, true)]
    [InlineData(200, """{"status":"success"}""", false, true)]
    [InlineData(200, """{"status":"success","code":"BSNG-0000","data":{}}""", false, true)]
    [InlineData(200, """{"status":"success","code":"BSNG-2002","data":{"message_id":"m1"}}""", false, true)]
    [InlineData(200, """{"status":"success","data":{"message_id":"bad id"}}""", false, true)]
    [InlineData(200, """{"status":"pending","data":{"message_id":"m1"}}""", false, true)]
    [InlineData(200, """{"status":"error","code":"BSNG-2002","data":{"message_id":"m1"}}""", false, true)]
    [InlineData(401, "{}", false, false)]
    [InlineData(404, "{}", false, false)]
    [InlineData(301, "{}", false, true)]
    [InlineData(302, """{"status":"error","code":"BSNG-2002"}""", false, true)]
    [InlineData(408, "{}", true, true)]
    [InlineData(429, "{}", true, true)]
    [InlineData(502, "{}", true, true)]
    [InlineData(500, """{"status":"success","data":{"message_id":"m1"}}""", true, true)]
    public void UnexpectedAndHttpFailures_PreserveAcceptanceUncertainty(int httpStatus, string body, bool transient, bool ambiguous)
    {
        using var json = JsonDocument.Parse(body);
        var result = BulkSmsNigeriaSmsResponseMapper.Map("bsng", json.RootElement, httpStatus);
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }
}
