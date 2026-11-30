using SmsBridge.Abstractions;
using SmsBridge.Providers.XCall;

namespace SmsBridge.ProviderTests;

public sealed class XCallResponseMapperTests
{
    private const string Recipient = "+2348012345678";

    [Fact]
    public void Delivered_UsesTheMatchingRecipientInsteadOfTheBroadcastId()
    {
        var result = Map("""
            {"result":"OK","broadcastId":"batch","messages":[
              {"to":"2348098765432","status":"REJECTED","messageId":"other"},
              {"to":"+2348012345678","status":"DELIVERED","messageId":"mine"}
            ]}
            """);

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Delivered);
        result.ProviderMessageId.Should().Be("mine");
    }

    [Theory]
    [InlineData("REJECTED", SmsDeliveryStatus.Failed, false)]
    [InlineData("EXPIRED", SmsDeliveryStatus.Undelivered, true)]
    public void RecipientFailure_MapsProviderStatusAndKeepsReference(
        string status, SmsDeliveryStatus expectedStatus, bool mayHaveBeenAccepted)
    {
        var result = Map($$"""
            {"result":"OK","messages":[{"to":"2348012345678","status":"{{status}}","messageId":"mine"}]}
            """);

        result.Success.Should().BeFalse();
        result.Status.Should().Be(expectedStatus);
        result.ProviderMessageId.Should().Be("mine");
        result.ErrorCode.Should().Be(status);
        result.MayHaveBeenAccepted.Should().Be(mayHaveBeenAccepted);
    }

    [Fact]
    public void ErrorEnvelope_FailsWithoutExposingProviderDescription()
    {
        var result = Map("""{"result":"ERROR","description":"Sensitive recipient information"}""");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("ERROR");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("Sensitive recipient information");
    }

    [Theory]
    [InlineData("not JSON")]
    [InlineData("[]")]
    [InlineData("""{"result":"OK","messages":{}}""")]
    [InlineData("""{"result":"OK","messages":[null,{"to":"2348098765432","status":"PENDING","messageId":"other"}]}""")]
    [InlineData("""{"result":"OK","messages":[{"to":"2348012345678","status":"PENDING"}]}""")]
    [InlineData("""{"result":"OK","messages":[{"to":"2348012345678","status":"UNKNOWN","messageId":"mine"}]}""")]
    public void UnexpectedAcknowledgement_IsAmbiguousFailure(string body)
    {
        var result = Map(body);

        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    private static SmsSendResult Map(string body) =>
        XCallSmsResponseMapper.FromResponse("xcall", Recipient, body);
}
