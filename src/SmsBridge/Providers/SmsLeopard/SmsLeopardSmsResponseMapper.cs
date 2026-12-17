using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.SmsLeopard;

internal static class SmsLeopardSmsResponseMapper
{
    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var recipient = body.SingleItem("recipients");
        var status = recipient.Text("status");
        if (status is not { Length: > 0 and <= 64 } || !status.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_'))
            status = null;
        var success = httpStatus is >= 200 and < 300;

        if (success && status == "queued")
        {
            var id = recipient.Identifier("id");
            return id is { Length: <= 128 } && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
                ? SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Queued)
                : Uncertain(provider, null, transient: false);
        }
        // Only queued recipients are sent. Any other documented status (invalid_phone, in_denylist,
        // restricted_send_time, ...) refuses the recipient, on a 201 or on the 400 "no valid recipients".
        if (status is not null and not "queued" && (success || httpStatus == 400))
            return SmsSendResult.Failed(provider, status, "SMSLeopard did not accept the recipient.");

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        // Documented 429 body: { error_code: too_many_requests, ... } refuses the request.
        if (httpStatus == 429 && body.Text("error_code") == "too_many_requests")
            return SmsSendResult.Failed(provider, "too_many_requests", "SMSLeopard rate-limited the SMS request.", isTransient: true);
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, httpCode, transient: true);
        // 400 (insufficient balance, missing sender or recipients), 401 and 404 (unknown sender ID).
        // The error message is free text, so only the HTTP status is kept.
        if (httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, httpCode, "SMSLeopard rejected the SMS request.");
        // 2xx without a queued recipient ID, or a 3xx: redirects are not followed, but the
        // endpoint may have processed the POST before redirecting.
        return Uncertain(provider, success ? null : httpCode, transient: false);
    }

    private static SmsSendResult Uncertain(string provider, string? code, bool transient) => new()
    {
        Provider = provider,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "SMSLeopard acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
