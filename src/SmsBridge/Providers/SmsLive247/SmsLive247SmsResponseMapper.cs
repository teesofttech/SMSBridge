using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.SmsLive247;

internal static class SmsLive247SmsResponseMapper
{
    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        // The send schema has no envelope, but the introduction says results arrive under "data".
        var result = body.Field("data").ValueKind == JsonValueKind.Object ? body.Field("data") : body;
        var id = result.Identifier("messageID");
        if (id is not { Length: > 0 and <= 128 } || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            id = null;
        var success = httpStatus is >= 200 and < 300;

        if (success && id is not null)
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);

        // The documented error envelope { code, message, errors } is a refusal, even on a 2xx.
        var errorCode = body.Field("code");
        if (success && errorCode.ValueKind == JsonValueKind.Number && errorCode.TryGetInt32(out var code) && code is >= 400 and < 600)
            return SmsSendResult.Failed(provider, code.ToString(CultureInfo.InvariantCulture), "SMSLive247 rejected the SMS request.");

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        // No rate-limit response is documented, so 429 is treated like 408/5xx: possibly processed.
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, httpCode, transient: true);
        // 401 is documented for missing or invalid keys; other 4xx refuse the request.
        if (httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, httpCode, "SMSLive247 rejected the SMS request.");
        // 2xx without a message ID, or a 3xx: redirects are not followed, but the endpoint may
        // have processed the POST before redirecting.
        return Uncertain(provider, success ? null : httpCode, transient: false);
    }

    private static SmsSendResult Uncertain(string provider, string? code, bool transient) => new()
    {
        Provider = provider,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "SMSLive247 acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
