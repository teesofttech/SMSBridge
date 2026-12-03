using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Kaleyra;

internal static class KaleyraSmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int status, string recipient)
    {
        if (status == 429)
            return SmsSendResult.Failed(provider, "429", "Kaleyra rate limited the request.", isTransient: true, mayHaveBeenAccepted: true);
        var item = body.SingleItem("data");
        var id = item.Text("message_id");
        var error = body.Field("error");
        var cleanError = error.ValueKind == JsonValueKind.Object && !error.EnumerateObject().Any();
        var count = body.Field("totalCount");
        if (status is 200 or 202 && cleanError && body.Field("code").ValueKind == JsonValueKind.Undefined &&
            count.ValueKind == JsonValueKind.Number && count.TryGetInt32(out var total) && total == 1 &&
            item.Text("recipient") == recipient && !string.IsNullOrWhiteSpace(id) && id.All(c => !char.IsControl(c)) &&
            !string.IsNullOrWhiteSpace(body.Text("id")))
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
        if (status is 408 or >= 500) return null;
        if (!string.IsNullOrWhiteSpace(id) || !string.IsNullOrWhiteSpace(body.Text("id")))
            return SmsSendResult.Failed(provider, null, "Kaleyra returned contradictory message information.", mayHaveBeenAccepted: true);
        var code = body.Text("code");
        if (status is 200 or 202 or 400 or 401 && code is
            "E106" or "E107" or "E110" or "E401" or "E402" or "E404" or "E405" or "E413" or "E414" or "E418" or "E425" or "E601" or "E604" or "E606" or "E607" or "E622" or "E907" &&
            body.Field("data") is { ValueKind: JsonValueKind.Array } data && data.GetArrayLength() == 0)
            return SmsSendResult.Failed(provider, code, "Kaleyra rejected the SMS submission.");
        return null;
    }
}
