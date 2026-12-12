using System.Globalization;
using SmsBridge.Abstractions;

namespace SmsBridge.Providers.FireText;

internal static class FireTextSmsResponseMapper
{
    /// <summary>
    /// Maps the documented plain-text reply "&lt;status&gt;:&lt;credits&gt; &lt;description&gt;" and the
    /// X-Message identifier header. Status 0 is queued; 1–12 are documented errors.
    /// </summary>
    internal static SmsSendResult Map(string provider, int httpStatus, string? body, string? messageHeader)
    {
        var status = ReadStatus(body);
        var headerPresent = !string.IsNullOrEmpty(messageHeader);
        var id = headerPresent && messageHeader!.Length <= 128 &&
            messageHeader.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? messageHeader : null;
        var success = httpStatus is >= 200 and < 300;

        if (success && status == 0 && (id is not null || !headerPresent))
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
        if (success && status is >= 1 and <= 12 && !headerPresent)
            return SmsSendResult.Failed(provider, status.Value.ToString(CultureInfo.InvariantCulture),
                "FireText rejected the SMS request.");

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        // FireText documents neither HTTP error statuses nor resubmission safety.
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, id, httpCode, transient: true);
        // A 4xx refuses the request. A 3xx is uncertain: redirects are not followed, but the endpoint
        // may have processed the POST before redirecting.
        if (id is null && httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, httpCode, "FireText rejected the SMS request.");
        return Uncertain(provider, id, success ? null : httpCode, transient: false);
    }

    private static int? ReadStatus(string? body)
    {
        var text = body?.Trim();
        var colon = text?.IndexOf(':') ?? -1;
        if (text is null || colon is < 1 or > 3)
            return null;
        var rest = text[(colon + 1)..];
        var credits = rest.TakeWhile(char.IsAsciiDigit).Count();
        return credits > 0 && int.TryParse(text[..colon], NumberStyles.None, CultureInfo.InvariantCulture, out var status)
            ? status
            : null;
    }

    private static SmsSendResult Uncertain(string provider, string? id, string? code, bool transient) => new()
    {
        Provider = provider,
        ProviderMessageId = id,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "FireText acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
