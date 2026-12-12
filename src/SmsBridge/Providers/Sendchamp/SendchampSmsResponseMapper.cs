using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Sendchamp;

internal static class SendchampSmsResponseMapper
{
    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var data = body.Field("data");
        if (data.ValueKind == JsonValueKind.Array)
            data = data.GetArrayLength() == 1 ? data[0] : default;
        var id = data.Text("id");
        if (id is not { Length: > 0 and <= 128 } || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            id = null;
        var envelope = body.Text("status")?.ToLowerInvariant();
        var smsStatus = data.Text("status")?.ToUpperInvariant();
        var success = httpStatus is >= 200 and < 300;

        if (success && envelope == "success" && id is not null)
        {
            switch (smsStatus)
            {
                case "SENT":
                    return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Sent);
                case "DELIVERED":
                    return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Delivered);
                case "FAILED" or "LOW FUNDS" or "REJECTED" or "EXPIRED":
                    return new SmsSendResult
                    {
                        Provider = provider,
                        ProviderMessageId = id,
                        Status = SmsDeliveryStatus.Failed,
                        ErrorCode = smsStatus,
                        ErrorMessage = "Sendchamp reported the message as not sent."
                    };
                default:
                    // "processing" (the documented submission status), PENDING or a new in-flight value.
                    return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
            }
        }

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        // Documented 429: "You have maxed your number of API calls for the provided time window."
        if (httpStatus == 429)
            return SmsSendResult.Failed(provider, httpCode, "Sendchamp rate-limited the SMS request.", isTransient: true);
        if (httpStatus is 408 or >= 500)
            return Uncertain(provider, id, httpCode, transient: true);
        // 400 validation, 401 missing/invalid key, 403 forbidden or insufficient funds, 404, 405.
        // A 4xx refuses the request. A 3xx is uncertain: redirects are not followed, but the endpoint
        // may have processed the POST before redirecting.
        if (id is null && httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, httpCode, "Sendchamp rejected the SMS request.");
        return Uncertain(provider, id, success ? null : httpCode, transient: false);
    }

    private static SmsSendResult Uncertain(string provider, string? id, string? code, bool transient) => new()
    {
        Provider = provider,
        ProviderMessageId = id,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "Sendchamp acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
