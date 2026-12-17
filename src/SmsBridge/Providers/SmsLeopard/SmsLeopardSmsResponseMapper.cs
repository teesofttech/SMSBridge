using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.SmsLeopard;

internal static class SmsLeopardSmsResponseMapper
{
    // The documented statuses of a recipient that was not sent.
    private static readonly string[] RefusedStatuses =
    [
        "invalid_phone", "in_denylist", "restricted_send_time", "unresolvable_variables",
        "airtel_message_length_exceeded", "failed"
    ];

    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var recipient = body.SingleItem("recipients");
        var status = recipient.Text("status");
        var success = httpStatus is >= 200 and < 300;

        if (success && status == "queued")
        {
            var id = recipient.Identifier("id");
            return id is { Length: <= 128 } && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
                ? SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Queued)
                : Uncertain(provider, null, transient: false);
        }
        // Only queued recipients are sent. A documented refusal status (invalid_phone, in_denylist,
        // restricted_send_time, ...) refuses the recipient, on a 201 or on the 400 "no valid recipients".
        // An unknown status does not confirm a refusal.
        if (status is not null && RefusedStatuses.Contains(status) && (success || httpStatus == 400))
            return SmsSendResult.Failed(provider, status, "SMSLeopard did not accept the recipient.");

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        // Documented 429 body: { error_code: too_many_requests, ... } refuses the request.
        if (httpStatus == 429 && body.Text("error_code") == "too_many_requests")
            return SmsSendResult.Failed(provider, "too_many_requests", "SMSLeopard rate-limited the SMS request.", isTransient: true);
        // Documented account-busy 429 { success: false, message, recipients: [] }: nothing was sent or charged.
        if (httpStatus == 429 && body.Field("success").ValueKind == JsonValueKind.False &&
            body.Field("recipients") is { ValueKind: JsonValueKind.Array } recipients && recipients.GetArrayLength() == 0 &&
            body.Text("message")?.StartsWith("Account busy", StringComparison.Ordinal) == true)
            return SmsSendResult.Failed(provider, "account_busy", "SMSLeopard was busy and did not send the SMS.", isTransient: true);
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
