using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.TheSmsWorks;

namespace SmsBridge.ProviderTests;

public sealed class TheSmsWorksResponseMapperTests
{
    // Synthetic: The SMS Works documents HTTP 201 and "a message ID" but no response example.
    // Field names follow its message/delivery-report schema (messageid, status, credits).
    internal const string Accepted = """{"messageid":"5ee9d6ba3b4f0b0f7c2b0a11","status":"SENT","credits":1}""";

    [Fact]
    public void Created_IsAcceptedWithMessageId()
    {
        using var json = JsonDocument.Parse(Accepted);
        var result = TheSmsWorksSmsResponseMapper.Map("works", json.RootElement, 201);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("works");
        result.ProviderMessageId.Should().Be("5ee9d6ba3b4f0b0f7c2b0a11");
        result.Status.Should().Be(SmsDeliveryStatus.Sent);
    }

    [Theory]
    [InlineData("SCHEDULED", SmsDeliveryStatus.Accepted)]
    [InlineData("SENT", SmsDeliveryStatus.Sent)]
    [InlineData("DELIVERED", SmsDeliveryStatus.Delivered)]
    [InlineData(null, SmsDeliveryStatus.Accepted)]
    [InlineData("QUEUED", SmsDeliveryStatus.Accepted)]
    public void SubmissionStatus_MapsToDeliveryStatus(string? status, SmsDeliveryStatus expected)
    {
        var statusJson = status is null ? "" : $",\"status\":\"{status}\"";
        using var json = JsonDocument.Parse($"{{\"messageId\":\"abc123\"{statusJson}}}");
        var result = TheSmsWorksSmsResponseMapper.Map("works", json.RootElement, 201);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("abc123");
        result.Status.Should().Be(expected);
    }

    [Theory]
    [InlineData(200)] [InlineData(202)]
    public void AnySuccessStatusWithMessageId_IsAccepted(int httpStatus)
    {
        using var json = JsonDocument.Parse(Accepted);
        var result = TheSmsWorksSmsResponseMapper.Map("works", json.RootElement, httpStatus);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("5ee9d6ba3b4f0b0f7c2b0a11");
    }

    [Theory]
    [InlineData("REJECTED", SmsDeliveryStatus.Failed)]
    [InlineData("UNDELIVERABLE", SmsDeliveryStatus.Undelivered)]
    [InlineData("EXPIRED", SmsDeliveryStatus.Failed)]
    public void TerminalFailureStatus_IsPermanentWithId(string status, SmsDeliveryStatus expected)
    {
        using var json = JsonDocument.Parse($"{{\"messageid\":\"abc123\",\"status\":\"{status}\"}}");
        var result = TheSmsWorksSmsResponseMapper.Map("works", json.RootElement, 201);
        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().Be("abc123");
        result.Status.Should().Be(expected);
        result.ErrorCode.Should().Be(status);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // Documented status/error codes; the error body shape itself is undocumented (synthetic envelopes).
    [Theory]
    [InlineData(400, """{"code":4004,"message":"Invalid destination number. private"}""", "4004")]
    [InlineData(400, """{"errorCode":"4012","message":"private"}""", "4012")]
    [InlineData(401, """{"code":4011}""", "4011")]
    [InlineData(402, """{"code":4021}""", "4021")]
    [InlineData(403, """{"code":4034}""", "4034")]
    [InlineData(403, "{}", "403")]
    [InlineData(400, """{"code":1234}""", "400")]
    [InlineData(400, """{"code":"abc"}""", "400")]
    public void DocumentedErrors_ArePermanentAndKeepCodes(int httpStatus, string body, string code)
    {
        using var json = JsonDocument.Parse(body);
        var result = TheSmsWorksSmsResponseMapper.Map("works", json.RootElement, httpStatus);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("private");
    }

    [Theory]
    [InlineData(201, "{}", false, true)]
    [InlineData(201, "[]", false, true)]
    [InlineData(201, """{"messageid":""}""", false, true)]
    [InlineData(201, """{"messageid":"bad id"}""", false, true)]
    [InlineData(400, """{"messageid":"abc"}""", false, true)]
    [InlineData(302, "{}", false, true)]
    [InlineData(308, "{}", false, true)]
    [InlineData(408, "{}", true, true)]
    [InlineData(429, "{}", true, true)]
    [InlineData(500, """{"code":5002}""", true, true)]
    [InlineData(503, "{}", true, true)]
    [InlineData(504, "{}", true, true)]
    public void UnexpectedAndHttpFailures_PreserveAcceptanceUncertainty(int httpStatus, string body, bool transient, bool ambiguous)
    {
        using var json = JsonDocument.Parse(body);
        var result = TheSmsWorksSmsResponseMapper.Map("works", json.RootElement, httpStatus);
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }
}
