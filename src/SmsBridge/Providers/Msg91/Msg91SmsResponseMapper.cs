using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Msg91;

internal static class Msg91SmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int status)
    {
        var id = body.Text("message");
        var success = body.Text("type") == "success";
        var validId = !string.IsNullOrWhiteSpace(id) && !id.Any(char.IsControl);
        if (status == 200 && success && validId &&
            body.Field("error").ValueKind == JsonValueKind.Undefined &&
            body.Field("errors").ValueKind == JsonValueKind.Undefined)
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
        if (status == 429)
            return SmsSendResult.Failed(provider, "429", "MSG91 rate limited the request.",
                isTransient: true, mayHaveBeenAccepted: true);
        if (status is 408 or >= 500)
            return null;
        if (success && validId)
            return SmsSendResult.Failed(provider, "ambiguous_response", "MSG91 returned contradictory submission results.",
                mayHaveBeenAccepted: true);
        // The current SMS reference documents only the success envelope. Do not
        // invent rejection/non-acceptance guarantees for other HTTP 200 payloads.
        return status switch
        {
            400 => SmsSendResult.Failed(provider, "400", "MSG91 rejected the request."),
            401 => SmsSendResult.Failed(provider, "401", "MSG91 rejected the authentication key."),
            403 => SmsSendResult.Failed(provider, "403", "MSG91 denied the request."),
            422 => SmsSendResult.Failed(provider, "422", "MSG91 rejected the request validation."),
            _ => null
        };
    }
}
