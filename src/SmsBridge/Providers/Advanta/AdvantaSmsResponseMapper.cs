using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Advanta;

internal static class AdvantaSmsResponseMapper
{
    private const string Accepted = "200";
    // 1005 and 1007 "Failed. System error" and 4090 "Internal Error. Try again after 5 minutes".
    private static readonly string[] SystemErrors = ["1005", "1007", "4090"];

    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        // A send returns one entry per number in "responses"; a request-wide refusal is a
        // top-level { response-code, response-description } object.
        var entry = body.SingleItem("responses");
        var hasResponses = body.Field("responses").ValueKind != JsonValueKind.Undefined;
        var code = Code(entry.ValueKind == JsonValueKind.Object ? entry : hasResponses ? default : body);
        var success = httpStatus is >= 200 and < 300;

        if (success && code == Accepted && entry.ValueKind == JsonValueKind.Object)
        {
            var id = entry.Identifier("messageid");
            return id is { Length: <= 128 } && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
                ? SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted)
                : Uncertain(provider, null, transient: false);
        }

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, code is null or Accepted ? httpCode : code, transient: true);
        if (code is not null and not Accepted && (success || httpStatus is >= 400 and < 500))
            return SystemErrors.Contains(code)
                ? Uncertain(provider, code, transient: true)
                : SmsSendResult.Failed(provider, code, "Advanta rejected the SMS request.");
        if (httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, httpCode, "Advanta rejected the SMS request.");
        // 2xx without a confirmed message ID, or a 3xx: redirects are not followed, but the
        // endpoint may have processed the POST before redirecting.
        return Uncertain(provider, success ? null : httpCode, transient: false);
    }

    /// <summary>The documented numeric response-code, sent as a number or a string of digits.</summary>
    private static string? Code(JsonElement element)
    {
        var code = element.Identifier("response-code");
        return code is { Length: <= 8 } && code.All(char.IsAsciiDigit) ? code : null;
    }

    private static SmsSendResult Uncertain(string provider, string? code, bool transient) => new()
    {
        Provider = provider,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "Advanta acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
