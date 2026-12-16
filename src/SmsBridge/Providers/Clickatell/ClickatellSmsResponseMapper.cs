using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Clickatell;

internal static class ClickatellSmsResponseMapper
{
    private const int RateLimit = 43;

    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var message = body.SingleItem("messages");
        var id = message.Identifier("apiMessageId");
        if (id is not { Length: > 0 and <= 128 } || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            id = null;
        var accepted = message.Field("accepted").ValueKind;
        var code = ErrorCode(message) ?? ErrorCode(body);
        var success = httpStatus is >= 200 and < 300;

        if (success && accepted == JsonValueKind.True && id is not null && code is null)
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);

        var codeText = code?.ToString(CultureInfo.InvariantCulture);
        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        // Error 43 "Rate limit" refuses the request (global or message level).
        if (code == RateLimit)
            return SmsSendResult.Failed(provider, codeText, "Clickatell rate-limited the SMS request.", isTransient: true);
        // Errors 18/19 are internal errors (HTTP 500/503); 408, undocumented 429 and 5xx may follow processing.
        if (code is 18 or 19 || httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, id, codeText ?? httpCode, transient: true);
        // A message explicitly not accepted, or a 4xx (400 validation, 401 key/IP, 402 balance, 404).
        if (accepted == JsonValueKind.False && code is not null || httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, codeText ?? httpCode, "Clickatell rejected the SMS request.");
        // 2xx without a confirmed single acceptance, or a 3xx: redirects are not followed, but the
        // endpoint may have processed the POST before redirecting.
        return Uncertain(provider, id, success ? codeText : codeText ?? httpCode, transient: false);
    }

    private static int? ErrorCode(JsonElement owner)
    {
        var code = owner.Field("error").Field("code");
        return code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out var value) ? value : null;
    }

    private static SmsSendResult Uncertain(string provider, string? id, string? code, bool transient) => new()
    {
        Provider = provider,
        ProviderMessageId = id,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "Clickatell acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
