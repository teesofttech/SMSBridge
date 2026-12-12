using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.MultiTexter;

internal static class MultiTexterSmsResponseMapper
{
    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var status = ReadStatus(body.Field("status"));
        var id = body.Text("msgid");
        // Message IDs are opaque tokens such as "msg_61260671ab383", never arbitrary provider text.
        if (id is not { Length: > 0 and <= 128 } || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            id = null;
        var success = httpStatus is >= 200 and < 300;

        if (success && status == 1 && id is not null)
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
        // MultiTexter reports rejections with HTTP 200 and a negative status (-2 login, -6 recipient).
        if (success && status < 0 && id is null)
            return SmsSendResult.Failed(provider, status.Value.ToString(CultureInfo.InvariantCulture),
                "MultiTexter rejected the SMS request.");

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        // MultiTexter documents neither rate limiting nor resubmission safety.
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, id, httpCode, transient: true);
        // A 4xx refuses the request. A 3xx is uncertain: redirects are not followed, but the endpoint
        // may have processed the POST before redirecting.
        if (id is null && httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, httpCode, "MultiTexter rejected the SMS request.");
        return Uncertain(provider, id, success ? null : httpCode, transient: false);
    }

    private static int? ReadStatus(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number when value.TryGetInt32(out var number) => number,
        JsonValueKind.String when int.TryParse(value.GetString(), NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out var number) => number,
        _ => null
    };

    private static SmsSendResult Uncertain(string provider, string? id, string? code, bool transient) => new()
    {
        Provider = provider,
        ProviderMessageId = id,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "MultiTexter acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
