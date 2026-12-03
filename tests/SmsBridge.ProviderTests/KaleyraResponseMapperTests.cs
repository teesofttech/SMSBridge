using System.Text.Json;
using SmsBridge.Providers.Kaleyra;

namespace SmsBridge.ProviderTests;

public sealed class KaleyraResponseMapperTests
{
    [Theory]
    [InlineData(1, "+447911123456", "{}", true)]
    [InlineData(2, "+447911123456", "{}", false)]
    [InlineData(1, "+447911123457", "{}", false)]
    [InlineData(1, "+447911123456", "{\"body\":\"rejected\"}", false)]
    public void Map_ChecksSingleRecipientAndErrorEnvelope(int count, string to, string error, bool success)
    {
        using var doc = JsonDocument.Parse($$"""{"id":"batch","totalCount":{{count}},"data":[{"message_id":"batch:1","recipient":"{{to}}"}],"error":{{error}}} """);
        var result = KaleyraSmsResponseMapper.Map("kaleyra", doc.RootElement, 200, "+447911123456");
        result!.Success.Should().Be(success);
        if (!success) result.MayHaveBeenAccepted.Should().BeTrue();
    }
}
