using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.FortySixElks;

internal static class FortySixElksSmsResponseMapper
{
    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var id = body.Text("id");
        // Message IDs are opaque tokens (for example "s70df..."), never arbitrary provider text.
        if (id is not { Length: > 0 and <= 128 } || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            id = null;
        var status = body.Text("status")?.ToLowerInvariant();
        var success = httpStatus is >= 200 and < 300;

        if (success && id is not null)
        {
            switch (status)
            {
                case "created":
                    return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
                case "sent":
                    return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Sent);
                case "delivered":
                    return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Delivered);
                case "failed":
                    // The message exists but 46elks reports it will not be delivered.
                    return new SmsSendResult
                    {
                        Provider = provider,
                        ProviderMessageId = id,
                        Status = SmsDeliveryStatus.Failed,
                        ErrorCode = "failed",
                        ErrorMessage = "46elks reported the SMS as failed."
                    };
            }
        }

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        // 46elks documents neither 429 nor resubmission safety, so retryable statuses stay uncertain.
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, id, httpCode, transient: true);
        // 46elks error bodies are undocumented (often plain text) and are never copied into results.
        // A 4xx refuses the request. A 3xx is uncertain: redirects are not followed, but the endpoint
        // may have processed the POST before redirecting.
        if (id is null && httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, httpCode, "46elks rejected the SMS request.");
        return Uncertain(provider, id, success ? null : httpCode, transient: false);
    }

    private static SmsSendResult Uncertain(string provider, string? id, string? code, bool transient) => new()
    {
        Provider = provider,
        ProviderMessageId = id,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "46elks acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
