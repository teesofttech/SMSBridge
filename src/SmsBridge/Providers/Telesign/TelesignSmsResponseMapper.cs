using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Telesign;

internal static class TelesignSmsResponseMapper
{
    // Final transaction failures from "All status and error codes"; the message will not be delivered.
    private static readonly HashSet<int> FinalFailures =
        [207, 210, 211, 220, 221, 222, 231, 237, 238, .. Enumerable.Range(500, 22)];

    // Temporary conditions: a fresh send may succeed later.
    private static readonly HashSet<int> TemporaryFailures = [210, 503, 505];

    /// <summary>Telesign asks clients to code against status.code rather than the HTTP status.</summary>
    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var reference = body.Text("reference_id");
        if (reference is not { Length: > 0 and <= 128 } || !reference.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            reference = null;
        var statusCode = body.Field("status").Field("code");
        int? code = statusCode.ValueKind == JsonValueKind.Number && statusCode.TryGetInt32(out var number) ? number : null;
        var codeText = code?.ToString(CultureInfo.InvariantCulture);
        var success = httpStatus is >= 200 and < 300;

        if (success && reference is not null && code is not null)
        {
            switch (code)
            {
                case 290 or 295:
                    return SmsSendResult.Succeeded(provider, reference, SmsDeliveryStatus.Accepted);
                case 292:
                    return SmsSendResult.Succeeded(provider, reference, SmsDeliveryStatus.Queued);
                case 203:
                    return SmsSendResult.Succeeded(provider, reference, SmsDeliveryStatus.Sent);
                case 200:
                    return SmsSendResult.Succeeded(provider, reference, SmsDeliveryStatus.Delivered);
                case var final when FinalFailures.Contains(final.Value):
                    return new SmsSendResult
                    {
                        Provider = provider,
                        ProviderMessageId = reference,
                        Status = SmsDeliveryStatus.Failed,
                        ErrorCode = codeText,
                        ErrorMessage = "Telesign reported the message as not delivered.",
                        IsTransientFailure = TemporaryFailures.Contains(final.Value)
                    };
            }
        }

        if (!success && code is not null)
        {
            // 10000 "System Unavailable": the outcome of this request is unknown.
            if (code == 10000)
                return Uncertain(provider, null, codeText, transient: true);
            // 10019 "Rate Limit Exceeded" refuses the request; a later or alternative send is safe.
            // Error bodies echo a reference_id, so it is not reported as a message ID on rejections.
            if (code == 10019)
                return Failed(provider, codeText, transient: true);
            // Documented 400/401/429 rejections (10xxx authentication/limits, 11xxx invalid, 12xxx missing).
            if (code is >= 10001 and <= 12999 && httpStatus is >= 400 and < 500)
                return Failed(provider, codeText, transient: false);
        }

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, null, httpCode, transient: true);
        // Error bodies echo a reference_id, so it is not evidence of acceptance on 4xx.
        // A 4xx refuses the request. A 3xx is uncertain: redirects are not followed, but the endpoint
        // may have processed the POST before redirecting.
        if (httpStatus is >= 400 and < 500)
            return Failed(provider, httpCode, transient: false);
        if (!success)
            return Uncertain(provider, null, httpCode, transient: false);
        // 2xx without a confirming code (250, 251, 599 or unknown): keep the reference for reconciliation.
        return Uncertain(provider, reference, null, transient: false);
    }

    private static SmsSendResult Failed(string provider, string? code, bool transient) => new()
    {
        Provider = provider,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "Telesign rejected the SMS request.",
        IsTransientFailure = transient
    };

    private static SmsSendResult Uncertain(string provider, string? reference, string? code, bool transient) => new()
    {
        Provider = provider,
        ProviderMessageId = reference,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "Telesign acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
