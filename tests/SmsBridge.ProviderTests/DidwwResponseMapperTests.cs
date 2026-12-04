using SmsBridge.Abstractions;
using SmsBridge.Providers.Didww;

namespace SmsBridge.ProviderTests;

public sealed class DidwwResponseMapperTests
{
    [Fact]
    public void Created_UsesDataIdAsAcceptedMessageId()
    {
        var result = DidwwSmsResponseMapper.FromResponse("didww",
            """{"data":{"type":"outbound_messages","id":"550e8400-e29b-41d4-a716-446655440000"}}""");

        result.Success.Should().BeTrue();
        result.Provider.Should().Be("didww");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("550e8400-e29b-41d4-a716-446655440000");
    }

    [Theory]
    [InlineData(400, false, false)]
    [InlineData(401, false, false)]
    [InlineData(415, false, false)]
    [InlineData(408, true, true)]
    [InlineData(429, true, false)]
    [InlineData(500, true, true)]
    public void HttpError_DoesNotIncludeProviderPayload(int status, bool transient, bool ambiguous)
    {
        var result = DidwwSmsResponseMapper.FromHttpError("didww", status);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(status.ToString());
        result.ErrorMessage.Should().Be($"DIDWW returned HTTP {status}.");
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    [Theory]
    [InlineData("not JSON")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"data":null}""")]
    [InlineData("""{"data":[]}""")]
    [InlineData("""{"data":{"type":"outbound_messages"}}""")]
    [InlineData("""{"data":{"type":"outbound_messages","id":42}}""")]
    [InlineData("""{"data":{"type":"outbound_messages","id":" "}}""")]
    public void UnexpectedAcknowledgement_IsAmbiguousFailure(string body)
    {
        var result = DidwwSmsResponseMapper.FromResponse("didww", body);

        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().BeNull();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }
}
