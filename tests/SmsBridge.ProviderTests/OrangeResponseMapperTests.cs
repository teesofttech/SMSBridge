using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.Orange;

namespace SmsBridge.ProviderTests;

public sealed class OrangeResponseMapperTests
{
    // The documented 201 body; resourceURL ends with the request's resource ID.
    internal const string Created = """
        {"outboundSMSMessageRequest":{"address":"tel:+2250700000000","senderAddress":"tel:+2250000","senderName":"MonService",
         "outboundSMSTextMessage":{"message":"Hello!"},
         "resourceURL":"https://api.orange.com/smsmessaging/v1/outbound/tel:+2250000/requests/f42f42e0-2347-42ee-b027-2f882f7fa447"}}
        """;

    [Fact]
    public void Created_IsAcceptedWithTheResourceId()
    {
        var result = Map(Created, 201);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("f42f42e0-2347-42ee-b027-2f882f7fa447");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Theory]
    [InlineData("""{"outboundSMSMessageRequest":{}}""")]
    [InlineData("""{"outboundSMSMessageRequest":{"resourceURL":"https://api.orange.com/smsmessaging/v1/outbound/tel:+2250000/requests/"}}""")]
    [InlineData("""{"outboundSMSMessageRequest":{"resourceURL":"https://api.orange.com/smsmessaging/v1/outbound/tel:+2250000"}}""")]
    [InlineData("""{"outboundSMSMessageRequest":{"resourceURL":"https://api.orange.com/smsmessaging/v1/outbound/tel:+2250000/requests/id with space"}}""")]
    [InlineData("""{"outboundSMSMessageRequest":{"resourceURL":12}}""")]
    [InlineData("[]")]
    [InlineData("")]
    public void SuccessWithoutResourceId_IsUncertainAndNotTransient(string body)
    {
        var result = Map(body, 201);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().BeNull();
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(400, """{"requestError":{"serviceException":{"messageId":"SVC0004","text":"No valid addresses provided in message part %1","variables":"tel:+2250700000000"}}}""", "SVC0004")]
    [InlineData(400, """{"requestError":{"serviceException":{"messageId":"SVC0280","text":"Message too long"}}}""", "SVC0280")]
    [InlineData(403, """{"requestError":{"policyException":{"messageId":"POL0001","text":"A policy error occurred"}}}""", "POL0001")]
    [InlineData(400, """{"code":24,"message":"Invalid body field","description":"private"}""", "24")]
    [InlineData(401, """{"code":41,"message":"Invalid credentials","description":"private"}""", "41")]
    [InlineData(403, """{"code":50,"message":"Access denied","description":"private"}""", "50")]
    [InlineData(404, "", "404")]
    public void DocumentedRefusals_ArePermanentWithTheirCode(int status, string body, string code)
    {
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("2250700000000").And.NotContain("private");
    }

    // Code 42 means the access token expired: the SMS was refused and the next send uses a new token.
    [Fact]
    public void ExpiredCredentials_AreTransientAndNotAccepted()
    {
        var result = Map("""{"code":42,"message":"Expired credentials","description":"private"}""", 401);
        result.ErrorCode.Should().Be("42");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // Code 53 "Too many requests" is the documented rate-limit refusal, on 429 or 403.
    [Theory]
    [InlineData(429)]
    [InlineData(403)]
    public void DocumentedRateLimit_IsTransientAndNotAccepted(int status)
    {
        var result = Map("""{"code":53,"message":"Too many requests","description":"private"}""", status);
        result.ErrorCode.Should().Be("53");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(429, "", "429", true)]
    [InlineData(429, "<html>Too Many Requests</html>", "429", true)]
    [InlineData(408, """{"code":63,"message":"Request time-out"}""", "63", true)]
    [InlineData(500, """{"code":1,"message":"Internal error"}""", "1", true)]
    [InlineData(503, """{"requestError":{"serviceException":{"messageId":"SVC1000","text":"No resources"}}}""", "SVC1000", true)]
    [InlineData(503, """{"code":6,"message":"Orange API is over capacity, retry later !"}""", "6", true)]
    [InlineData(504, "", "504", true)]
    [InlineData(409, """{"requestError":{"serviceException":{"messageId":"SVC0005","text":"private"}}}""", "SVC0005", false)]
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
    [InlineData("""{"requestError":{"serviceException":{"messageId":"SVC 0001 +2250700000000"}}}""")]
    [InlineData("""{"code":"forty"}""")]
    [InlineData("""{"code":1.5}""")]
    public void UntrustedErrorCodes_FallBackToTheHttpStatus(string body)
    {
        Map(body, 400).ErrorCode.Should().Be("400");
    }

    private static SmsSendResult Map(string body, int status)
    {
        JsonElement root = default;
        try { root = JsonDocument.Parse(body).RootElement; } catch (JsonException) { }
        return OrangeSmsResponseMapper.Map("orange", root, status);
    }
}
