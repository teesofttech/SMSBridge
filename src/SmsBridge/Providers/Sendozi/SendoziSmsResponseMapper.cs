using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Sendozi;

internal static class SendoziSmsResponseMapper
{
    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var data = body.Field("data");
        // message_id is present only when exactly one recipient was accepted; batch_id always.
        var id = Token(data.Identifier("message_id"), 128);
        var batchId = Token(data.Identifier("batch_id"), 128);
        var accepted = body.Field("success").ValueKind == JsonValueKind.True;
        var success = httpStatus is >= 200 and < 300;

        if (success && accepted && id is not null)
        {
            var status = string.Equals(data.Text("status"), "queued", StringComparison.OrdinalIgnoreCase)
                ? SmsDeliveryStatus.Queued
                : SmsDeliveryStatus.Accepted;
            return SmsSendResult.Succeeded(provider, id, status);
        }
        if (success && accepted && batchId is not null)
        {
            // The batch was created but no message ID came back: with accepted_count 0 the only
            // recipient was suppressed, DND-skipped or invalid; otherwise acceptance is unconfirmed.
            var acceptedCount = data.Field("accepted_count");
            if (acceptedCount.ValueKind == JsonValueKind.Number && acceptedCount.TryGetInt32(out var count) && count == 0)
                return new SmsSendResult
                {
                    Provider = provider,
                    ProviderMessageId = batchId,
                    Status = SmsDeliveryStatus.Failed,
                    ErrorCode = "recipient_not_accepted",
                    ErrorMessage = "Sendozi did not accept the recipient."
                };
            return Uncertain(provider, null, transient: false, batchId);
        }

        var errorCode = Token(body.Field("error").Text("code"), 64);
        // An explicit error envelope is a refusal, even on an undocumented 2xx.
        if (success && !accepted && errorCode is not null)
            return SmsSendResult.Failed(provider, errorCode, "Sendozi rejected the SMS request.");
        var code = errorCode ?? httpStatus.ToString(CultureInfo.InvariantCulture);
        // Documented 429 rate_limit_exceeded refuses the request and carries Retry-After.
        if (httpStatus == 429 && errorCode == "rate_limit_exceeded")
            return SmsSendResult.Failed(provider, code, "Sendozi rate-limited the SMS request.", isTransient: true);
        // 5xx (queue_unavailable, wallet_unavailable, provider_not_configured, internal_error), 408,
        // and a 429 without the documented body, which may come from a gateway.
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, code, transient: true);
        // 409 idempotency_conflict: the key was already used by a request that may have been accepted.
        if (httpStatus == 409)
            return Uncertain(provider, code, transient: false);
        // Documented 400/401/403/404/405/413 refusals: validation, auth, sender ID, balance, KYC.
        if (httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, code, "Sendozi rejected the SMS request.");
        // 2xx without a confirmed acceptance, or a 3xx: redirects are not followed, but the endpoint
        // may have processed the POST before redirecting.
        return Uncertain(provider, success ? null : code, transient: false);
    }

    private static string? Token(string? value, int maxLength) =>
        value is { Length: > 0 } && value.Length <= maxLength && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')
            ? value
            : null;

    private static SmsSendResult Uncertain(string provider, string? code, bool transient, string? id = null) => new()
    {
        Provider = provider,
        ProviderMessageId = id,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "Sendozi acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
