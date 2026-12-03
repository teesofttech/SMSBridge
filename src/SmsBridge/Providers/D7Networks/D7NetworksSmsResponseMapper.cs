using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.D7Networks;

internal static class D7NetworksSmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int status)
    {
        var id = body.Text("request_id");
        var state = body.Text("status");
        var validId = !string.IsNullOrWhiteSpace(id) && !id.Any(char.IsControl);
        var hasError = body.Field("detail").ValueKind != JsonValueKind.Undefined ||
                       body.Field("error").ValueKind != JsonValueKind.Undefined;
        if (status == 200 && state == "accepted" && validId && !hasError)
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
        // Non-acceptance on every possible intermediary 429 is not established.
        if (status == 429)
            return SmsSendResult.Failed(provider, "429", "D7 Networks rate limited the request.",
                isTransient: true, mayHaveBeenAccepted: true);
        if (status is 408 or >= 500)
            return null;
        if (status == 200 && state == "rejected" && !hasError)
            return SmsSendResult.Failed(provider, "provider_rejected", "D7 Networks rejected the request.");
        if (validId && status != 200)
            return SmsSendResult.Failed(provider, "ambiguous_response", "D7 Networks returned contradictory submission results.",
                mayHaveBeenAccepted: true);
        return status switch
        {
            400 => SmsSendResult.Failed(provider, "400", "D7 Networks rejected the request."),
            401 => SmsSendResult.Failed(provider, "401", "D7 Networks rejected the authentication token."),
            402 => SmsSendResult.Failed(provider, "402", "D7 Networks rejected the request due to insufficient credit."),
            403 => SmsSendResult.Failed(provider, "403", "D7 Networks denied the request."),
            404 => SmsSendResult.Failed(provider, "404", "D7 Networks could not find the requested resource."),
            422 => SmsSendResult.Failed(provider, "422", "D7 Networks rejected the request validation."),
            _ => null
        };
    }
}
