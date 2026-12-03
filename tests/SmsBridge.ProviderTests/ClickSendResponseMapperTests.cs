using System.Text.Json;
using SmsBridge.Providers.ClickSend;

namespace SmsBridge.ProviderTests;

public sealed class ClickSendResponseMapperTests
{
    [Theory]
    [InlineData("{\"response_code\":\"SUCCESS\",\"data\":{\"messages\":[{\"to\":\"+61422222222\",\"status\":\"SUCCESS\",\"message_id\":\"id\"}]}}")]
    [InlineData("{\"response_code\":\"INVALID_CREDENTIALS\",\"data\":{\"messages\":[{\"status\":\"SUCCESS\",\"message_id\":\"id\"}]}}")]
    [InlineData("{\"response_code\":\"SUCCESS\",\"data\":{\"messages\":[{\"to\":\"+61411111111\",\"status\":\"SUCCESS\",\"message_id\":12}]}}")]
    [InlineData("{\"response_code\":\"INVALID_CREDENTIALS\",\"data\":{\"messages\":[{\"status\":\"SUCCESS\",\"message_id\":\"accepted\"},{\"status\":\"INVALID_CREDENTIALS\"}]}}")]
    [InlineData("{\"response_code\":\"INVALID_CREDENTIALS\",\"data\":{\"messages\":[{\"status\":\"INVALID_CREDENTIALS\",\"message_id\":12}]}}")]
    [InlineData("{\"response_code\":\"INVALID_CREDENTIALS\",\"data\":{\"messages\":[{\"message_id\":\"\"}]}}")]
    [InlineData("{\"response_code\":\"INVALID_CREDENTIALS\",\"data\":{\"messages\":{\"message_id\":\"accepted\"}}}")]
    public void Map_DoesNotAcceptContradictoryOrMalformedSuccess(string json)
    {
        using var document = JsonDocument.Parse(json);
        ClickSendSmsResponseMapper.Map("clicksend", document.RootElement, 200, "+61411111111").Should().BeNull();
    }
}
