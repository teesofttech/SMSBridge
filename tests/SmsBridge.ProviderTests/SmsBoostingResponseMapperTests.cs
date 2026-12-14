using SmsBridge.Abstractions;
using SmsBridge.Providers.SmsBoosting;

namespace SmsBridge.ProviderTests;

public sealed class SmsBoostingResponseMapperTests
{
    private const string Provider = "smsboosting";

    [Theory]
    [InlineData("""{"success":true,"code":200,"result":{"id":"q-1"}}""", "q-1")]
    [InlineData("""{"success":true,"code":200,"result":{"messageId":"q-2"}}""", "q-2")]
    [InlineData("""{"success":true,"code":200,"result":{"msgId":"q-3"}}""", "q-3")]
    [InlineData("""{"success":true,"code":200,"result":{"queryId":"q-4"}}""", "q-4")]
    [InlineData("""{"success":true,"code":200,"result":{"id":987654321012345678}}""", "987654321012345678")]
    public void Map_AcceptsDocumentedEnvelopeWithQueryId(string body, string expectedId)
    {
        var result = SmsBoostingSmsResponseMapper.Map(Provider, 200, body);

        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be(expectedId);
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Fact]
    public void Map_SuccessFalseIsPermanentRejectionWithEnvelopeCode()
    {
        var result = SmsBoostingSmsResponseMapper.Map(Provider, 200,
            """{"success":false,"code":"AUTH","message":"invalid key","result":null}""");

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("AUTH");
        result.IsTransientFailure.Should().BeFalse();
    }

    [Theory]
    [InlineData("""{"success":true,"result":{}}""")]
    [InlineData("not json")]
    [InlineData(null)]
    public void Map_UnexpectedSuccessIsPossiblyAccepted(string? body)
    {
        var result = SmsBoostingSmsResponseMapper.Map(Provider, 200, body);

        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(408, true, true)]
    [InlineData(429, true, false)]
    [InlineData(503, true, true)]
    [InlineData(400, false, false)]
    [InlineData(401, false, false)]
    public void Map_HttpErrors(int status, bool transient, bool possiblyAccepted)
    {
        var result = SmsBoostingSmsResponseMapper.Map(Provider, status, "{}");

        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(possiblyAccepted);
    }
}
