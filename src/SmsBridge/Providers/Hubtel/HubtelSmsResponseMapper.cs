using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Hubtel;

internal static class HubtelSmsResponseMapper
{
    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var field = body.Field("status");
        int? status = field.ValueKind == JsonValueKind.Number && field.TryGetInt32(out var number) ? number : null;
        var id = body.Text("messageId");
        // Message IDs are opaque tokens, never arbitrary provider diagnostics.
        if (id is not { Length: > 0 and <= 128 } || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            id = null;

        if (httpStatus is >= 200 and < 300 && status == 0 && id is not null)
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        var transient = httpStatus is 408 or 429 or >= 500;
        var conflicting = status == 0 || id is not null;
        // Hubtel does not establish safe resubmission semantics for rate limiting.
        if (transient)
            return Uncertain(provider, id, httpCode, true);
        if (!conflicting && status is 1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 12 or 100)
            return SmsSendResult.Failed(provider, status.Value.ToString(CultureInfo.InvariantCulture),
                "Hubtel rejected the SMS submission.");
        if (!conflicting && httpStatus is 400 or 401 or 402 or 403 or 404 or 422)
            return SmsSendResult.Failed(provider, httpCode, "Hubtel rejected the SMS request.");
        return Uncertain(provider, id, httpStatus is >= 200 and < 300 ? null : httpCode, false);
    }

    private static SmsSendResult Uncertain(string provider, string? id, string? code, bool transient) => new()
    {
        Provider = provider,
        ProviderMessageId = id,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "Hubtel acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
