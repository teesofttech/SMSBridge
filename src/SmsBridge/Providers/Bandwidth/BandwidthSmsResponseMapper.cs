using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Bandwidth;

internal static class BandwidthSmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int status)
    {
        // Only the documented 202 response with a message ID establishes acceptance.
        var id = body.Text("id");
        if (status == 202 && !string.IsNullOrWhiteSpace(id) &&
            id.All(c => !char.IsControl(c)) &&
            body.Field("type").ValueKind == JsonValueKind.Undefined &&
            body.Field("description").ValueKind == JsonValueKind.Undefined)
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);

        // Bandwidth documents rejection for its own HTTP errors. Keep every 429
        // conservative, including malformed/proxy responses whose origin is uncertain.
        // See docs/bandwidth-contract-verification.md for the reviewed sources and policy.
        if (status == 429)
            return SmsSendResult.Failed(provider, "429", "Bandwidth rate limited the request.",
                isTransient: true, mayHaveBeenAccepted: true);

        if (status is 408 or >= 500 || status is >= 200 and < 300)
            return null;

        // Error bodies may echo phone numbers or text. Map the documented HTTP statuses
        // to safe descriptions instead of copying arbitrary type, description or fieldErrors.
        if (!string.IsNullOrWhiteSpace(id))
            return SmsSendResult.Failed(provider, status.ToString(CultureInfo.InvariantCulture),
                "Bandwidth returned contradictory HTTP and message results.", mayHaveBeenAccepted: true);

        return status switch
        {
            400 => SmsSendResult.Failed(provider, "400", "Bandwidth rejected the request."),
            401 => SmsSendResult.Failed(provider, "401", "Bandwidth rejected the authentication credentials."),
            403 => SmsSendResult.Failed(provider, "403", "Bandwidth denied the request."),
            404 => SmsSendResult.Failed(provider, "404", "Bandwidth could not find the requested resource."),
            415 => SmsSendResult.Failed(provider, "415", "Bandwidth rejected the request media type."),
            _ => null
        };
    }
}
