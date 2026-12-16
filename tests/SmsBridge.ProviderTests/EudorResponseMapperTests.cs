using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.Eudor;

namespace SmsBridge.ProviderTests;

public sealed class EudorResponseMapperTests
{
    // Bulk SMS API v1.1 (October 2026), section 2 sample response, checked 16 December 2026.
    internal const string Success = """
        {"ref_id":"REQ001","request_id":"sms-5f4g3d2s2c","status":"success","message_count":1,
         "recipient_count":1,"units":2.0}
        """;

    [Fact]
    public void DocumentedSuccess_IsAcceptedWithRequestId()
    {
        var result = Map(Success, 200);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("eudor");
        result.ProviderMessageId.Should().Be("sms-5f4g3d2s2c");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Fact]
    public void NumericRequestId_IsAccepted()
    {
        var result = Map("""{"ref_id":"REQ001","request_id":98765,"status":"success"}""", 200);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("98765");
    }

    // "status" is documented as success, failed or error.
    [Theory]
    [InlineData("failed")]
    [InlineData("error")]
    public void RefusedStatus_IsPermanent(string status)
    {
        var result = Map($$$"""{"ref_id":"REQ001","request_id":"sms-1","status":"{{{status}}}"}""", 200);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(status);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // Section 8: 400 bad request, 401 invalid key or IP not whitelisted.
    [Theory]
    [InlineData(400, """{"error":"invalid_recipient","error_description":"Recipient +2340000000000 is invalid."}""", "invalid_recipient")]
    [InlineData(401, """{"error":"unauthorized","error_description":"private"}""", "unauthorized")]
    [InlineData(400, """{"error":"bad token!","error_description":"private"}""", "400")]
    [InlineData(401, "", "401")]
    public void ClientErrors_ArePermanentWithEudorCode(int status, string body, string code)
    {
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.ErrorMessage.Should().NotContain("2340000000000").And.NotContain("private");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // 429 is documented as the per-client rate limit, a refusal.
    [Fact]
    public void RateLimit_IsTransientAndNotAccepted()
    {
        var result = Map("""{"error":"rate_limited"}""", 429);
        result.ErrorCode.Should().Be("rate_limited");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // A 429 without Eudor's { error, error_description } body may come from a gateway, so the
    // refusal is not confirmed.
    [Theory]
    [InlineData("")]
    [InlineData("<html>Too Many Requests</html>")]
    [InlineData("{}")]
    public void RateLimitWithoutEudorErrorBody_IsTransientAndUncertain(string body)
    {
        var result = Map(body, 429);
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    // 409 means the ref_id was already used: an earlier request with it may have been accepted.
    [Fact]
    public void DuplicateReference_IsUncertainAndNotTransient()
    {
        var result = Map("""{"error":"duplicate_request"}""", 409);
        result.ErrorCode.Should().Be("duplicate_request");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(500)] [InlineData(503)] [InlineData(408)]
    public void ServerErrors_AreTransientAndUncertain(int status)
    {
        var result = Map("<html>private</html>", status);
        result.ErrorCode.Should().Be(status.ToString());
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(200, """{"status":"success"}""", null)]
    [InlineData(200, """{"status":"success","request_id":"bad id!"}""", null)]
    [InlineData(200, """{"status":"queued","request_id":"sms-1"}""", null)]
    [InlineData(200, "not json", null)]
    [InlineData(302, "", "302")]
    public void UnconfirmedOrRedirected_IsUncertainAndNotTransient(int status, string body, string? code)
    {
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    private static SmsSendResult Map(string body, int status)
    {
        JsonElement root = default;
        try { root = JsonDocument.Parse(body).RootElement; } catch (JsonException) { }
        return EudorSmsResponseMapper.Map("eudor", root, status);
    }
}
