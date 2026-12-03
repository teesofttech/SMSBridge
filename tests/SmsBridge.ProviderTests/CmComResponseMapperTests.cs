using System.Text.Json;
using SmsBridge.Providers.CmCom;

namespace SmsBridge.ProviderTests;

public sealed class CmComResponseMapperTests
{
    [Theory]
    [InlineData(0, "Accepted", 0, "00447911123456", null, true)]
    [InlineData(0, "Accepted", 0, "00447911123456", "reference", true)]
    [InlineData(201, "Accepted", 0, "00447911123456", "reference", false)]
    [InlineData(0, "Accepted", 304, "00447911123456", "reference", false)]
    [InlineData(0, "Accepted", 0, "00447911123457", "reference", false)]
    [InlineData(0, "Accepted", 0, "00447911123456", "other-reference", false)]
    public void Map_ChecksPerMessageAndCorrelation(int topCode, string status, int code, string to, string? reference, bool success)
    {
        var json = JsonSerializer.Serialize(new { errorCode = topCode, messages = new[] { new { status, messageErrorCode = code, to, reference } } });
        using var doc = JsonDocument.Parse(json);
        var result = CmComSmsResponseMapper.Map("cmcom", doc.RootElement, 200, "00447911123456", "reference");
        result!.Success.Should().Be(success);
        if (!success) result.MayHaveBeenAccepted.Should().BeTrue();
    }
}
