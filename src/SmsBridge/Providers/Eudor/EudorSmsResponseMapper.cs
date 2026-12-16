using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Eudor;

internal static class EudorSmsResponseMapper
{
    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var id = body.Identifier("request_id");
        if (!IsToken(id, 128, allowHyphen: true))
            id = null;
        var status = body.Text("status")?.ToLowerInvariant();
        var error = body.Text("error");
        if (!IsToken(error, 64, allowHyphen: false))
            error = null;
        var success = httpStatus is >= 200 and < 300;

        if (success && status == "success" && id is not null)
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
        if (success && status is "failed" or "error")
            return SmsSendResult.Failed(provider, error ?? status, "Eudor rejected the SMS request.");

        var code = error ?? httpStatus.ToString(CultureInfo.InvariantCulture);
        // Documented 429 with Eudor's error body: the per-client rate limit refuses the request.
        if (httpStatus == 429 && error is not null)
            return SmsSendResult.Failed(provider, code, "Eudor rate-limited the SMS request.", isTransient: true);
        // 408, 5xx, and a 429 without Eudor's error body, which may come from a gateway.
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, code, transient: true);
        // Documented 409: the ref_id was already used, so an earlier request may have been accepted.
        if (httpStatus == 409)
            return Uncertain(provider, code, transient: false);
        // Documented 400 (bad request) and 401 (invalid key or IP not whitelisted); other 4xx refuse too.
        if (httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, code, "Eudor rejected the SMS request.");
        // 2xx without a confirmed request ID, or a 3xx: redirects are not followed, but the endpoint
        // may have processed the POST before redirecting.
        return Uncertain(provider, success ? null : code, transient: false);
    }

    private static bool IsToken(string? value, int maxLength, bool allowHyphen) =>
        value is { Length: > 0 } && value.Length <= maxLength &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_' || allowHyphen && c == '-');

    private static SmsSendResult Uncertain(string provider, string? code, bool transient) => new()
    {
        Provider = provider,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "Eudor acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
