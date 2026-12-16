using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.Sendozi;

namespace SmsBridge.ProviderTests;

public sealed class SendoziResponseMapperTests
{
    // 202 shape from the SMS API page (data.message_id is present when exactly one recipient
    // was accepted), checked 16 December 2026.
    internal const string Queued = """
        {"success":true,"data":{"batch_id":"bat_9b1f2a4c6d8e0f13","message_id":"msg_4c1e7a2b9d0f3e65",
         "channel":"sms","mode":"production","status":"queued","requested_count":1,"accepted_count":1,
         "duplicates_removed":0,"invalid_count":0,"suppressed_count":0,"dnd_skipped_count":0,
         "consent_rejected_count":0,"estimated_cost_kobo":700,"reserved_cost_kobo":700,"type":"single"},
         "request_id":"req_6fddf1f66c77787f"}
        """;

    [Fact]
    public void DocumentedAcceptance_IsQueuedWithMessageId()
    {
        var result = Map(Queued, 202);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("sendozi");
        result.ProviderMessageId.Should().Be("msg_4c1e7a2b9d0f3e65");
        result.Status.Should().Be(SmsDeliveryStatus.Queued);
    }

    [Fact]
    public void AcceptanceWithoutQueuedStatus_IsAccepted()
    {
        var result = Map("""{"success":true,"data":{"batch_id":"bat_1","message_id":"msg_1","status":"processing"}}""", 202);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("msg_1");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    // message_id is only returned when exactly one recipient was accepted, so a batch with
    // accepted_count 0 (suppressed, DND-skipped or invalid inside the batch) did not send.
    [Fact]
    public void BatchWithNoAcceptedRecipient_IsPermanentFailure()
    {
        var result = Map("""{"success":true,"data":{"batch_id":"bat_1","status":"queued","accepted_count":0,"dnd_skipped_count":1}}""", 202);
        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().Be("bat_1");
        result.ErrorCode.Should().Be("recipient_not_accepted");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData("""{"success":true,"data":{"batch_id":"bat_1","status":"queued"}}""")]
    [InlineData("""{"success":true,"data":{"batch_id":"bat_1","accepted_count":1}}""")]
    public void BatchWithoutMessageId_IsUncertainAndKeepsBatchId(string body)
    {
        var result = Map(body, 202);
        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().Be("bat_1");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    // Documented error codes; the code is stable, the message is not copied.
    [Theory]
    [InlineData(400, "invalid_recipient")]
    [InlineData(400, "recipient_dnd")]
    [InlineData(400, "message_policy_violation")]
    [InlineData(401, "unauthorized")]
    [InlineData(403, "insufficient_balance")]
    [InlineData(403, "sender_id_not_approved")]
    [InlineData(413, "payload_too_large")]
    public void DocumentedRefusals_ArePermanentWithSendoziCode(int status, string code)
    {
        var result = Map($$$"""{"success":false,"error":{"code":"{{{code}}}","message":"private","resolution":"private"},"request_id":"req_1"}""", status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.ErrorMessage.Should().NotContain("private");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // Documented 429 example: a refusal with Retry-After.
    [Fact]
    public void RateLimit_IsTransientAndNotAccepted()
    {
        var result = Map("""
            {"success":false,"error":{"code":"rate_limit_exceeded","message":"Too many API send requests for this workspace.",
             "resolution":"Try again in about 23 seconds.","retry_after_seconds":23},"request_id":"req_1"}
            """, 429);
        result.ErrorCode.Should().Be("rate_limit_exceeded");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // Only the documented rate_limit_exceeded body is a confirmed refusal; a bare 429 from a
    // gateway or an unknown body does not prove the request was refused.
    [Theory]
    [InlineData("")]
    [InlineData("<html>Too Many Requests</html>")]
    [InlineData("""{"success":false,"error":{"code":"something_else"}}""")]
    public void UndocumentedRateLimit_IsTransientAndUncertain(string body)
    {
        var result = Map(body, 429);
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(503, "queue_unavailable")]
    [InlineData(503, "DELIVERY_TEMPORARILY_UNAVAILABLE")]
    [InlineData(500, "internal_error")]
    public void ServerErrors_AreTransientAndUncertain(int status, string code)
    {
        var result = Map($$$"""{"success":false,"error":{"code":"{{{code}}}"}}""", status);
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(408, "", "408")]
    [InlineData(502, "<html>private</html>", "502")]
    public void UnexplainedServerErrors_UseHttpCode(int status, string body, string code)
    {
        var result = Map(body, status);
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    // idempotency_conflict: the key was already used, so an earlier request may have been accepted.
    [Fact]
    public void IdempotencyConflict_IsUncertainAndNotTransient()
    {
        var result = Map("""{"success":false,"error":{"code":"idempotency_conflict"}}""", 409);
        result.ErrorCode.Should().Be("idempotency_conflict");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(202, """{"success":true,"data":{"status":"queued"}}""", null)]
    [InlineData(202, """{"success":false,"data":{"message_id":"msg_1"}}""", null)]
    [InlineData(202, """{"success":true,"data":{"message_id":"bad id!"}}""", null)]
    [InlineData(202, "not json", null)]
    [InlineData(302, "", "302")]
    public void UnconfirmedOrRedirected_IsUncertainAndNotTransient(int status, string body, string? code)
    {
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Fact]
    public void NumericIds_AreRead()
    {
        var result = Map("""{"success":true,"data":{"message_id":123456,"batch_id":789,"status":"queued"}}""", 202);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("123456");
    }

    // The error envelope on a 2xx is still an explicit refusal.
    [Fact]
    public void SuccessStatusWithErrorEnvelope_IsPermanentWithCode()
    {
        var result = Map("""{"success":false,"error":{"code":"insufficient_balance","message":"private"}}""", 200);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("insufficient_balance");
        result.ErrorMessage.Should().NotContain("private");
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Fact]
    public void MalformedErrorCode_FallsBackToHttpCode()
    {
        var result = Map("""{"success":false,"error":{"code":"not a token!"}}""", 400);
        result.ErrorCode.Should().Be("400");
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    private static SmsSendResult Map(string body, int status)
    {
        JsonElement root = default;
        try { root = JsonDocument.Parse(body).RootElement; } catch (JsonException) { }
        return SendoziSmsResponseMapper.Map("sendozi", root, status);
    }
}
