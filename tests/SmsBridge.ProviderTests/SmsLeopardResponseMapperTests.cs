using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.SmsLeopard;

namespace SmsBridge.ProviderTests;

public sealed class SmsLeopardResponseMapperTests
{
    internal const string Queued = """
        {"success":true,"message":"Sent to 1/1. Cost KES 0.90",
         "recipients":[{"id":"eb4647b2-2695-4aba-958e-0b39d965f6d0","cost":0.9,"number":"+254700000001","status":"queued"}]}
        """;

    [Fact]
    public void Queued_IsAcceptedWithTheRecipientId()
    {
        var result = Map(Queued, 201);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("eb4647b2-2695-4aba-958e-0b39d965f6d0");
        result.Status.Should().Be(SmsDeliveryStatus.Queued);
    }

    // A recipient rejected inside an HTTP 201 is a permanent failure with the documented status.
    [Theory]
    [InlineData("invalid_phone")]
    [InlineData("in_denylist")]
    [InlineData("restricted_send_time")]
    [InlineData("unresolvable_variables")]
    [InlineData("airtel_message_length_exceeded")]
    [InlineData("failed")]
    public void RejectedRecipientInSuccessResponse_IsPermanent(string status)
    {
        var result = Map($$"""
            {"success":true,"message":"Sent to 0/1. Cost KES 0","recipients":[{"id":"","cost":0,"number":"000000","status":"{{status}}"}]}
            """, 201);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(status);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("000000");
    }

    // With no queued recipient the documented response is 400 "no valid recipients" with the same list.
    [Fact]
    public void NoValidRecipients_KeepsTheRecipientStatus()
    {
        var result = Map("""
            {"success":false,"message":"no valid recipients","recipients":[{"id":"","cost":0,"number":"000000","status":"invalid_phone"}]}
            """, 400);
        result.ErrorCode.Should().Be("invalid_phone");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(401, """{"success":false,"message":"Unauthorized. Invalid API credentials.","recipients":[]}""", "401")]
    [InlineData(400, """{"success":false,"message":"Account has insufficient credits (KES 0.50) to complete this transaction. It requires KES 0.90 credits","recipients":[]}""", "400")]
    [InlineData(404, """{"success":false,"message":"Unrecognized sender id. Sender ID test is not assigned to the account","recipients":[]}""", "404")]
    [InlineData(400, """{"success":false,"message":"Source (sender id) is not defined","recipients":[]}""", "400")]
    public void DocumentedErrors_ArePermanentWithTheHttpStatus(int status, string body, string code)
    {
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("KES").And.NotContain("Unrecognized");
    }

    [Fact]
    public void DocumentedRateLimit_IsTransientAndNotAccepted()
    {
        var result = Map("""{"error_code":"too_many_requests","error_message":"Too many server requests","status_code":429}""", 429);
        result.ErrorCode.Should().Be("too_many_requests");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // Documented account-busy 429: "Nothing was sent and nothing was charged".
    [Fact]
    public void AccountBusy_IsTransientAndNotAccepted()
    {
        var result = Map("""{"success":false,"message":"Account busy, please retry the request.","recipients":[]}""", 429);
        result.ErrorCode.Should().Be("account_busy");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // Only documented recipient statuses are refusals; an unknown status does not confirm one.
    [Theory]
    [InlineData("""{"success":true,"recipients":[{"id":"","status":"pending"}]}""", 201)]
    [InlineData("""{"success":true,"recipients":[{"id":"","status":"sent"}]}""", 200)]
    public void UnknownRecipientStatus_IsUncertain(string body, int status)
    {
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().BeNull();
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(429, "", "429", true)]
    [InlineData(429, """{"success":false,"message":"something else","recipients":[{"id":"a","status":"queued"}]}""", "429", true)]
    [InlineData(429, """{"error_code":"something_else"}""", "429", true)]
    [InlineData(500, """{"success":false,"message":"Unable to perform request, please retry.","recipients":[]}""", "500", true)]
    [InlineData(503, "<html>private</html>", "503", true)]
    [InlineData(408, "", "408", true)]
    [InlineData(302, "", "302", false)]
    public void AmbiguousOutcomes_AreReportedAsPossiblyAccepted(int status, string body, string code, bool transient)
    {
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData("""{"success":true,"recipients":[{"id":"","status":"queued"}]}""")]
    [InlineData("""{"success":true,"recipients":[{"id":"id with space","status":"queued"}]}""")]
    [InlineData("""{"success":true,"recipients":[{"id":"a","status":"queued"},{"id":"b","status":"queued"}]}""")]
    [InlineData("""{"success":true,"recipients":[{"id":"a","status":"Not A Status!"}]}""")]
    [InlineData("""{"success":true,"recipients":[]}""")]
    [InlineData("""{"success":true}""")]
    [InlineData("[]")]
    [InlineData("")]
    public void UnconfirmedSuccess_IsUncertainAndNotTransient(string body)
    {
        var result = Map(body, 201);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().BeNull();
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    private static SmsSendResult Map(string body, int status)
    {
        JsonElement root = default;
        try { root = JsonDocument.Parse(body).RootElement; } catch (JsonException) { }
        return SmsLeopardSmsResponseMapper.Map("smsleopard", root, status);
    }
}
