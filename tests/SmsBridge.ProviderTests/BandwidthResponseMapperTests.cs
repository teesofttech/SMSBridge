using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.Bandwidth;

namespace SmsBridge.ProviderTests;

public sealed class BandwidthResponseMapperTests
{
    [Fact]
    public void Accepted_MapsDocumentedMessageId()
    {
        using var document = JsonDocument.Parse("""
            {"id":"1589228074636lm4k2je7j7jklbn2","owner":"+15551113333",
             "applicationId":"93de2206-9669-4e07-948d-329f4b722ee2"}
            """);
        var result = BandwidthSmsResponseMapper.Map("bandwidth", document.RootElement, 202)!;
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("1589228074636lm4k2je7j7jklbn2");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Theory]
    [InlineData(200, """{"id":"message-123"}""")]
    [InlineData(201, """{"id":"message-123"}""")]
    [InlineData(202, """{}""")]
    [InlineData(202, """{"id":123}""")]
    [InlineData(202, """{"id":" "}""")]
    [InlineData(202, """{"id":"message-123","type":"error","description":"contradictory"}""")]
    [InlineData(202, """[]""")]
    public void UnexpectedSuccessfulResponse_DoesNotAssertAcceptance(int status, string json)
    {
        using var document = JsonDocument.Parse(json);
        BandwidthSmsResponseMapper.Map("bandwidth", document.RootElement, status).Should().BeNull();
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(415)]
    public void DocumentedRejections_ReturnSafeHttpClassification(int status)
    {
        using var document = JsonDocument.Parse("""
            {"type":"error","description":"private-password +15552223333 private-message",
             "fieldErrors":[{"fieldName":"to","description":"private-message"}]}
            """);
        var result = BandwidthSmsResponseMapper.Map("bandwidth", document.RootElement, status)!;
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(status.ToString(System.Globalization.CultureInfo.InvariantCulture));
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("private-password").And.NotContain("+15552223333").And.NotContain("private-message");
    }

    [Fact]
    public void RateLimited_IsTransientButAcceptanceUncertain()
    {
        using var document = JsonDocument.Parse("""{"type":"error","description":"rate limited"}""");
        var result = BandwidthSmsResponseMapper.Map("bandwidth", document.RootElement, 429)!;
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("429");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Fact]
    public void RejectionWithMessageId_IsContradictory()
    {
        using var document = JsonDocument.Parse("""{"id":"message-123","type":"error","description":"rejected"}""");
        var result = BandwidthSmsResponseMapper.Map("bandwidth", document.RootElement, 400)!;
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }
}
