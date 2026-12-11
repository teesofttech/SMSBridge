using SmsBridge.Abstractions;
using SmsBridge.Providers.SmsPortal;

namespace SmsBridge.ProviderTests;

public sealed class SmsPortalResponseMapperTests
{
    [Fact]
    public void AcceptedSend_PreservesLargeEventIdWithoutLosingPrecision()
    {
        var result = SmsPortalSmsResponseMapper.FromResponse("portal",
            """{"statusCode":0,"errors":[],"sendResponse":{"eventId":9007199254740993,"messages":1,"parts":2,"errorReport":{"faults":[]}}}""");
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("portal");
        result.ProviderMessageId.Should().Be("9007199254740993");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    [Theory]
    [InlineData("""{"statusCode":1,"errors":[{"errorCode":"InsufficientCredits","errorMessage":"private"}],"sendResponse":{"messages":0}}""", "InsufficientCredits", false, false)]
    [InlineData("""{"statusCode":0,"errors":[],"sendResponse":{"messages":0,"errorReport":{"faults":[{"status":"private","errorMessage":"private"}]}}}""", "send_rejected", false, false)]
    [InlineData("""{"statusCode":0,"errors":[{"errorCode":"InternalServerError"}],"sendResponse":{"messages":0}}""", "InternalServerError", true, true)]
    [InlineData("""{"statusCode":0,"errors":[{"errorCode":"private"}],"sendResponse":{"messages":1}}""", "send_rejected", false, true)]
    [InlineData("""{"statusCode":1,"errors":[]}""", "send_rejected", false, true)]
    public void ErrorsAndFaults_AreFailuresWithoutExposingProviderText(string body, string code, bool transient, bool ambiguous)
    {
        var result = SmsPortalSmsResponseMapper.FromResponse("portal", body);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.ErrorMessage.Should().NotContain("private");
        result.ProviderMessageId.Should().BeNull();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not JSON")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"statusCode":0,"errors":[],"sendResponse":{"eventId":123,"messages":0,"errorReport":{"faults":[]}}}""")]
    [InlineData("""{"statusCode":0,"errors":[],"sendResponse":{"eventId":123,"messages":2,"errorReport":{"faults":[]}}}""")]
    [InlineData("""{"statusCode":0,"errors":[],"sendResponse":{"eventId":0,"messages":1,"errorReport":{"faults":[]}}}""")]
    [InlineData("""{"statusCode":0,"errors":[],"sendResponse":{"messages":1,"errorReport":{"faults":[]}}}""")]
    [InlineData("""{"statusCode":0,"sendResponse":{"eventId":123,"messages":1,"errorReport":{"faults":[]}}}""")]
    [InlineData("""{"statusCode":0,"errors":[],"sendResponse":{"eventId":123,"messages":1}}""")]
    public void UnprovenAcceptance_IsAmbiguous(string body)
    {
        var result = SmsPortalSmsResponseMapper.FromResponse("portal", body);
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }
}
