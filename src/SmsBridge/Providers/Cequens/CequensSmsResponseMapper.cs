using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Cequens;

internal static class CequensSmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int status)
    {
        var data = body.Field("data");
        var sent = data.Field("SentSMSIDs");
        var id = data.SingleItem("SentSMSIDs").Text("SMSId");
        var code = body.Field("replyCode");
        var invalid = data.Text("InvalidRecipients");
        var hasIds = sent.ValueKind == JsonValueKind.Array && sent.GetArrayLength() > 0;
        if (status == 200 && code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out var reply) && reply == 0 &&
            !string.IsNullOrWhiteSpace(id) && !id.Any(char.IsControl) && invalid == "" &&
            body.Field("error").ValueKind == JsonValueKind.Undefined)
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
        if (status == 429)
            return SmsSendResult.Failed(provider, "429", "Cequens rate limited the request.",
                isTransient: true, mayHaveBeenAccepted: true);
        if (status is 408 or >= 500)
            return null;
        if (hasIds)
            return SmsSendResult.Failed(provider, "ambiguous_response", "Cequens returned contradictory submission results.",
                mayHaveBeenAccepted: true);
        if (code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out var rejection) && rejection == -1)
            return SmsSendResult.Failed(provider, "provider_rejected", "Cequens rejected the request.");
        if (status == 200 && code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out var result) && result == 0 &&
            !string.IsNullOrWhiteSpace(invalid))
            return SmsSendResult.Failed(provider, "invalid_recipient", "Cequens rejected the recipient.");
        return status switch
        {
            400 => SmsSendResult.Failed(provider, "400", "Cequens rejected the request."),
            401 => SmsSendResult.Failed(provider, "401", "Cequens rejected the authentication token."),
            _ => null
        };
    }
}
