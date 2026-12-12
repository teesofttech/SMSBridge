using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.GatewayApi;

namespace SmsBridge.ProviderTests;

public sealed class GatewayApiResponseMapperTests
{
    // Current Mobile Messaging API's /mobile/single response example.
    internal const string Accepted = """
        {"msg_id":"01JNN696A9E0WS89FPYGT15NBX","recipient":4512345678,"reference":null}
        """;

    [Fact]
    public void DocumentedResponse_IsAcceptedWithOpaqueId()
    {
        using var json = JsonDocument.Parse(Accepted);
        var result = GatewayApiSmsResponseMapper.Map("gateway", json.RootElement, 202, 4512345678);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("gateway");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("01JNN696A9E0WS89FPYGT15NBX");
    }

    [Theory]
    [InlineData(202, "{}", false, true)]
    [InlineData(202, "[]", false, true)]
    [InlineData(202, "{\"ids\":[123]}", false, true)]
    [InlineData(202, "{\"msg_id\":123,\"recipient\":4512345678}", false, true)]
    [InlineData(202, """{"msg_id":" ","recipient":4512345678}""", false, true)]
    [InlineData(202, "{\"msg_id\":\"id\",\"recipient\":4512345679}", false, true)]
    [InlineData(202, "{\"msg_id\":\"id\",\"recipient\":\"4512345678\"}", false, true)]
    [InlineData(202, "{\"msg_id\":\"id\"}", false, true)]
    [InlineData(200, "{\"msg_id\":\"id\",\"recipient\":4512345678}", false, true)]
    [InlineData(400, "{}", false, false)]
    [InlineData(403, "{}", false, false)]
    [InlineData(422, "{\"detail\":[{\"input\":\"private\",\"msg\":\"private\"}]}", false, false)]
    [InlineData(403, "{\"msg_id\":\"id\"}", false, true)]
    [InlineData(408, "{}", true, true)]
    [InlineData(429, "{}", true, true)]
    [InlineData(500, "{}", true, true)]
    [InlineData(503, "{}", true, true)]
    public void FailureMapping_IsSafeForFailover(int httpStatus, string body, bool transient, bool uncertain)
    {
        using var json = JsonDocument.Parse(body);
        var result = GatewayApiSmsResponseMapper.Map("gateway", json.RootElement, httpStatus, 4512345678);
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(uncertain);
        result.ErrorMessage.Should().NotContain("private");
    }

    [Fact]
    public void FutureIdFormat_IsNotRestrictedToUlid()
    {
        using var json = JsonDocument.Parse("""{"msg_id":"future-message-id","recipient":4512345678,"reference":null,"extra":true}""");
        GatewayApiSmsResponseMapper.Map("gateway", json.RootElement, 202, 4512345678).Success.Should().BeTrue();
    }
}
