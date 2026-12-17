using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.OnfonMedia;

internal static class OnfonMediaSmsResponseMapper
{
    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var code = ErrorCode(body);
        var success = httpStatus is >= 200 and < 300;

        if (success && code == "0")
        {
            var id = body.SingleItem("Data").Identifier("MessageId");
            return id is { Length: <= 128 } && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
                ? SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted)
                : Uncertain(provider, null, transient: false);
        }

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, code is null or "0" ? httpCode : code, transient: true);
        // ErrorCode 0 is the documented success; any other code refuses the request. Onfon does
        // not publish its error codes, so the code is kept and the description is not copied.
        if (code is not null and not "0" && (success || httpStatus is >= 400 and < 500))
            return SmsSendResult.Failed(provider, code, "Onfon Media rejected the SMS request.");
        if (httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, httpCode, "Onfon Media rejected the SMS request.");
        // 2xx without a confirmed message ID, or a 3xx: redirects are not followed, but the
        // endpoint may have processed the POST before redirecting.
        return Uncertain(provider, success ? null : httpCode, transient: false);
    }

    /// <summary>The integer ErrorCode, sent as a number or a string of digits.</summary>
    private static string? ErrorCode(JsonElement body)
    {
        var value = body.Field("ErrorCode");
        if (value.ValueKind == JsonValueKind.Number)
            return value.TryGetInt32(out var number) ? number.ToString(CultureInfo.InvariantCulture) : null;
        return value.ValueKind == JsonValueKind.String &&
               int.TryParse(value.GetString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed)
            ? parsed.ToString(CultureInfo.InvariantCulture)
            : null;
    }

    private static SmsSendResult Uncertain(string provider, string? code, bool transient) => new()
    {
        Provider = provider,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "Onfon Media acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
