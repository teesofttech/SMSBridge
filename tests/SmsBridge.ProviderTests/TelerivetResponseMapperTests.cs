using SmsBridge.Abstractions;
using SmsBridge.Providers.Telerivet;

namespace SmsBridge.ProviderTests;

public sealed class TelerivetResponseMapperTests
{
    [Theory]
    [InlineData("{\"id\":\"SMabc\"}")]
    [InlineData("{\"id\":\"SMabc\",\"status\":null}")]
    [InlineData("{\"id\":\"SMabc\",\"status\":\"\"}")]
    [InlineData("{\"id\":\"SMabc\",\"status\":\" \\t\\r\\n\"}")]
    public void IncompleteAcknowledgement_ReturnsPossiblyAcceptedFailure(string body)
    {
        var result = TelerivetSmsResponseMapper.FromResponse("telerivet", body);

        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Fact]
    public void Processing_ReturnsAcceptedWithMessageId()
    {
        var result = TelerivetSmsResponseMapper.FromResponse("telerivet",
            """{"id":"SMabc","status":"processing"}""");

        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("SMabc");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Fact]
    public void DocumentedMessage_ReturnsIdAndStatus()
    {
        var result = TelerivetSmsResponseMapper.FromResponse("telerivet",
            """{"id":"SM1629708e59c5c781","direction":"outgoing","status":"sent","to_number":"private","content":"private"}""");

        result.Success.Should().BeTrue();
        result.Provider.Should().Be("telerivet");
        result.ProviderMessageId.Should().Be("SM1629708e59c5c781");
        result.Status.Should().Be(SmsDeliveryStatus.Sent);
    }

    [Fact]
    public void PendingReview_ReturnsScheduledMessageId()
    {
        var result = TelerivetSmsResponseMapper.FromResponse("telerivet",
            """{"status":"pending_review","scheduled_message_id":"SEa502e6f9d23f1cb6","url":"https://telerivet.com/x"}""");

        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("SEa502e6f9d23f1cb6");
    }

    [Fact]
    public void ErrorObject_UsesCodeWithoutMessageOrParam()
    {
        var result = TelerivetSmsResponseMapper.FromResponse("telerivet",
            """{"error":{"code":"invalid_param","message":"private","param":"private"}}""");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("invalid_param");
        result.ErrorMessage.Should().NotContain("private");
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(402, """{"error":{"code":"payment_required","message":"private"}}""", "payment_required", false, false)]
    [InlineData(429, """{"error":{"code":"rate_limited"}}""", "rate_limited", true, false)]
    [InlineData(502, null, "502", true, true)]
    public void HttpErrors_ClassifyRetryAndAmbiguity(int status, string? body, string code, bool transient, bool ambiguous)
    {
        var result = TelerivetSmsResponseMapper.FromHttpError("telerivet", status, body);

        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("private");
    }
}
