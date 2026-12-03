using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Taqnyat;

internal static class TaqnyatSmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int status, string recipient)
    {
        if (status == 429) return SmsSendResult.Failed(provider, "429", "Taqnyat rate limited the request.", isTransient: true, mayHaveBeenAccepted: true);
        if (status == 201 && body.Field("statusCode").ValueKind == JsonValueKind.Number && body.Field("statusCode").TryGetInt32(out var code) && code == 201)
        {
            var id = body.Identifier("messageId");
            var count = body.Field("totalCount");
            // The published accepted field is a bracketed string with an optional trailing comma.
            if (id is { Length: > 0 } && id.All(char.IsAsciiDigit) && count.ValueKind == JsonValueKind.Number &&
                count.TryGetInt32(out var total) && total == 1 && Numbers(body.Text("accepted")) is { Length: 1 } accepted &&
                accepted[0] == recipient && Numbers(body.Text("rejected")) is { Length: 0 })
                return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
            return null;
        }
        if (status is >= 400 and < 500 && status != 408)
            return SmsSendResult.Failed(provider, status.ToString(CultureInfo.InvariantCulture), "Taqnyat rejected the request.");
        return null;
    }
    private static string[]? Numbers(string? text)
    {
        var value = text?.Trim();
        if (value is null || !value.StartsWith('[') || !value.EndsWith(']')) return null;
        var contents = value[1..^1].Trim();
        if (contents.Length == 0) return [];
        if (contents.EndsWith(',')) contents = contents[..^1];
        var values = contents.Split(',').Select(x => x.Trim()).ToArray();
        return values.All(x => x.Length > 0 && x.All(char.IsAsciiDigit)) ? values : null;
    }
}
