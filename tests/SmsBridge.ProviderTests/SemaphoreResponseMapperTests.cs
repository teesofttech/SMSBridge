using SmsBridge.Abstractions;
using SmsBridge.Providers.Semaphore;

namespace SmsBridge.ProviderTests;

public sealed class SemaphoreResponseMapperTests
{
    [Fact]
    public void Accepted_UsesNumericMessageIdWithoutLosingPrecision()
    {
        var result = SemaphoreSmsResponseMapper.FromResponse("semaphore",
            """[{"message_id":9007199254740993,"recipient":"639171234567","status":"Pending"}]""");

        result.Success.Should().BeTrue();
        result.Provider.Should().Be("semaphore");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("9007199254740993");
    }

    [Fact]
    public void Accepted_AcceptsAStringMessageId()
    {
        var result = SemaphoreSmsResponseMapper.FromResponse("semaphore",
            """[{"message_id":"12345","status":"Queued"}]""");

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Queued);
        result.ProviderMessageId.Should().Be("12345");
    }

    [Theory]
    [InlineData("failed", "failed")]
    [InlineData("Failed", "failed")]
    [InlineData("refunded", "refunded")]
    [InlineData("REFUNDED", "refunded")]
    public void RejectedStatus_IsNonTransientAndSuppressesTheMessageId(string status, string expectedCode)
    {
        var result = SemaphoreSmsResponseMapper.FromResponse("semaphore",
            $$"""[{"message_id":777,"status":"{{status}}","message":"Sensitive provider text"}]""");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(expectedCode);
        result.ErrorMessage.Should().Be("Semaphore rejected the message.");
        result.ProviderMessageId.Should().BeNull();
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(400, false, false)]
    [InlineData(401, false, false)]
    [InlineData(402, false, false)]
    [InlineData(422, false, false)]
    [InlineData(408, true, true)]
    [InlineData(429, true, false)]
    [InlineData(500, true, true)]
    [InlineData(503, true, true)]
    public void HttpError_DoesNotIncludeProviderPayload(int status, bool transient, bool ambiguous)
    {
        var result = SemaphoreSmsResponseMapper.FromHttpError("semaphore", status);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(status.ToString());
        result.ErrorMessage.Should().Be($"Semaphore returned HTTP {status}.");
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    [Theory]
    [InlineData("not JSON")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("[[]]")]
    [InlineData("[\"639171234567\"]")]
    [InlineData("""{"message_id":12345}""")]
    [InlineData("""{"number":["The number field is required."]}""")]
    [InlineData("""[{"status":"Pending"}]""")]
    [InlineData("""[{"message_id":null,"status":"Pending"}]""")]
    [InlineData("""[{"message_id":-1,"status":"Pending"}]""")]
    [InlineData("""[{"message_id":12.5,"status":"Pending"}]""")]
    [InlineData("""[{"message_id":" ","status":"Pending"}]""")]
    public void UnexpectedAcknowledgement_IsAmbiguousFailure(string body)
    {
        var result = SemaphoreSmsResponseMapper.FromResponse("semaphore", body);

        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().BeNull();
        result.MayHaveBeenAccepted.Should().BeTrue();
        result.ErrorMessage.Should().Be("Semaphore returned a malformed or unexpected success response.");
    }
}
