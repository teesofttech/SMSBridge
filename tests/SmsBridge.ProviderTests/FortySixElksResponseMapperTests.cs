using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.FortySixElks;

namespace SmsBridge.ProviderTests;

public sealed class FortySixElksResponseMapperTests
{
    // 46elks POST /a1/sms documentation example, checked 12 December 2026.
    internal const string Created = """
        {"status":"created","direction":"outgoing","from":"YourCompany","created":"2024-05-04T13:37:42.314100",
         "parts":1,"to":"+46700000000","cost":5000,"message":"This is the message sent to the phone.",
         "id":"s70df59406a1b4643b96f3f91e0bfb7b0"}
        """;

    [Fact]
    public void DocumentedExample_IsAcceptedWithId()
    {
        using var json = JsonDocument.Parse(Created);
        var result = FortySixElksSmsResponseMapper.Map("elks", json.RootElement, 200);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("elks");
        result.ProviderMessageId.Should().Be("s70df59406a1b4643b96f3f91e0bfb7b0");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ErrorCode.Should().BeNull();
    }

    [Theory]
    [InlineData("created", SmsDeliveryStatus.Accepted)]
    [InlineData("CREATED", SmsDeliveryStatus.Accepted)]
    [InlineData("sent", SmsDeliveryStatus.Sent)]
    [InlineData("delivered", SmsDeliveryStatus.Delivered)]
    public void DocumentedStatuses_MapToDeliveryStatus(string status, SmsDeliveryStatus expected)
    {
        using var json = JsonDocument.Parse($$"""{"status":"{{status}}","id":"s1"}""");
        var result = FortySixElksSmsResponseMapper.Map("elks", json.RootElement, 200);
        result.Success.Should().BeTrue();
        result.Status.Should().Be(expected);
        result.ProviderMessageId.Should().Be("s1");
    }

    [Fact]
    public void FailedStatus_IsPermanentFailureWithId()
    {
        using var json = JsonDocument.Parse("""{"status":"failed","id":"s1","message":"private body"}""");
        var result = FortySixElksSmsResponseMapper.Map("elks", json.RootElement, 200);
        result.Success.Should().BeFalse();
        result.Status.Should().Be(SmsDeliveryStatus.Failed);
        result.ProviderMessageId.Should().Be("s1");
        result.ErrorCode.Should().Be("failed");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("private");
    }

    // Synthetic envelopes: 46elks does not document error bodies or unexpected acknowledgements.
    [Theory]
    [InlineData(200, "{}", false, true)]
    [InlineData(200, "[]", false, true)]
    [InlineData(200, """{"status":"created"}""", false, true)]
    [InlineData(200, """{"id":"s1"}""", false, true)]
    [InlineData(200, """{"status":"queued","id":"s1"}""", false, true)]
    [InlineData(200, """{"status":"created","id":""}""", false, true)]
    [InlineData(200, """{"status":"created","id":"bad id with spaces"}""", false, true)]
    [InlineData(200, """{"status":"created","id":42}""", false, true)]
    [InlineData(400, "{}", false, false)]
    [InlineData(401, "{}", false, false)]
    [InlineData(402, "{}", false, false)]
    [InlineData(403, "{}", false, false)]
    [InlineData(404, "{}", false, false)]
    [InlineData(400, """{"status":"created","id":"s1"}""", false, true)]
    [InlineData(301, "{}", false, true)]
    [InlineData(307, "{}", false, true)]
    [InlineData(405, "{}", false, false)]
    [InlineData(409, "{}", false, false)]
    [InlineData(413, "{}", false, false)]
    [InlineData(415, "{}", false, false)]
    [InlineData(408, "{}", true, true)]
    [InlineData(429, "{}", true, true)]
    [InlineData(500, "{}", true, true)]
    [InlineData(503, """{"status":"created","id":"s1"}""", true, true)]
    public void UnexpectedAndHttpFailures_PreserveAcceptanceUncertainty(int status, string body, bool transient, bool ambiguous)
    {
        using var json = JsonDocument.Parse(body);
        var result = FortySixElksSmsResponseMapper.Map("elks", json.RootElement, status);
        result.Success.Should().BeFalse();
        result.Status.Should().Be(SmsDeliveryStatus.Failed);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    [Fact]
    public void UnparsedBody_UsesHttpClassification()
    {
        FortySixElksSmsResponseMapper.Map("elks", default, 401).ErrorCode.Should().Be("401");
        FortySixElksSmsResponseMapper.Map("elks", default, 200).MayHaveBeenAccepted.Should().BeTrue();
    }
}
