using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.Hubtel;

namespace SmsBridge.ProviderTests;

public sealed class HubtelResponseMapperTests
{
    // Hubtel Quick Send reference sample, checked 12 December 2026.
    internal const string Accepted = """
        {"rate":0.0309,"messageId":"9c5f3edc-529e-4182-959b-aeb17b9ddad4","status":0,
         "networkId":"62001","clientReference":null,"statusDescription":"request submitted successfully"}
        """;

    [Theory]
    [InlineData(200)]
    [InlineData(201)]
    public void DocumentedAcknowledgement_IsAccepted(int httpStatus)
    {
        using var json = JsonDocument.Parse(Accepted);
        var result = HubtelSmsResponseMapper.Map("ghana", json.RootElement, httpStatus);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("ghana");
        result.ProviderMessageId.Should().Be("9c5f3edc-529e-4182-959b-aeb17b9ddad4");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    // Synthetic envelopes exercise the documented SMS status codes, not live responses.
    [Theory]
    [InlineData(100)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)]
    [InlineData(8)] [InlineData(12)]
    public void DocumentedRejection_IsPermanentEvenOnHttpSuccess(int code)
    {
        using var json = JsonDocument.Parse($"{{\"status\":{code},\"statusDescription\":\"private content\"}}");
        var result = HubtelSmsResponseMapper.Map("ghana", json.RootElement, 201);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code.ToString(System.Globalization.CultureInfo.InvariantCulture));
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("private");
    }

    [Theory]
    [InlineData(200, "{}", false, true)]
    [InlineData(200, "[]", false, true)]
    [InlineData(200, "{\"status\":0}", false, true)]
    [InlineData(200, "{\"status\":999}", false, true)]
    [InlineData(200, "{\"status\":\"0\",\"messageId\":\"id\"}", false, true)]
    [InlineData(200, "{\"status\":1,\"messageId\":\"id\"}", false, true)]
    [InlineData(401, "{}", false, false)]
    [InlineData(402, "{}", false, false)]
    [InlineData(403, "{}", false, false)]
    [InlineData(400, "{\"status\":0,\"messageId\":\"id\"}", false, true)]
    [InlineData(408, "{}", true, true)]
    [InlineData(429, "{}", true, true)]
    [InlineData(503, "{\"status\":1}", true, true)]
    public void UncertainAndHttpFailures_PreserveAcceptanceUncertainty(int status, string body, bool transient, bool ambiguous)
    {
        using var json = JsonDocument.Parse(body);
        var result = HubtelSmsResponseMapper.Map("ghana", json.RootElement, status);
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }
}
