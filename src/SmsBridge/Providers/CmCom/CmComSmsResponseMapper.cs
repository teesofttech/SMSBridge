using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.CmCom;

internal static class CmComSmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int status, string recipient, string reference)
    {
        if (status == 429)
            return SmsSendResult.Failed(provider, "429", "CM.com rate limited the request.", isTransient: true, mayHaveBeenAccepted: true);
        if (status is not (200 or 400)) return null;
        var item = body.SingleItem("messages");
        var itemStatus = item.Text("status");
        var topCode = Number(body, "errorCode");
        var itemCode = Number(item, "messageErrorCode");
        var returnedReference = item.Text("reference");
        var matches = item.Text("to") == recipient && (returnedReference is null || returnedReference == reference);
        if (status == 200 && topCode == 0 && itemStatus == "Accepted" && itemCode == 0 && matches)
            // CM.com returns the caller's reference, not a provider-assigned message ID.
            return SmsSendResult.Succeeded(provider, reference, SmsDeliveryStatus.Accepted);
        if (itemStatus == "Accepted")
            return SmsSendResult.Failed(provider, null, "CM.com returned contradictory acceptance information.", mayHaveBeenAccepted: true);
        if (itemStatus == "Rejected" && matches && itemCode is > 0 && KnownCode(itemCode.Value))
            return SmsSendResult.Failed(provider, itemCode.Value.ToString(CultureInfo.InvariantCulture), "CM.com rejected the SMS submission.");
        if (body.Field("messages") is { ValueKind: JsonValueKind.Array } messages && messages.GetArrayLength() == 0 &&
            topCode is > 0 && KnownCode(topCode.Value))
            return SmsSendResult.Failed(provider, topCode.Value.ToString(CultureInfo.InvariantCulture), "CM.com rejected the SMS request.");
        return null;
    }
    private static int? Number(JsonElement body, string name) => body.Field(name) is { ValueKind: JsonValueKind.Number } value &&
        value.TryGetInt32(out var number) ? number : null;
    private static bool KnownCode(int code) => code is 101 or 102 or 103 or 201 or 202 or 203 or 301 or 302 or 303 or 304 or 305 or 307 or 401 or 402 or 403;
}
