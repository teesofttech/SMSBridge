using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.BulkSmsNigeria;

internal static class BulkSmsNigeriaSmsResponseMapper
{
    private const string SuccessCode = "BSNG-0000";

    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var status = body.Text("status")?.ToLowerInvariant();
        var code = ProviderCode(body.Text("code")) ?? ProviderCode(body.Field("error").Text("code"));
        var data = body.Field("data");
        // The main reference shows data.message_id; the code examples show data.id.
        var id = data.Text("message_id") ?? data.Text("id");
        if (id is not { Length: > 0 and <= 128 } || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            id = null;
        var success = httpStatus is >= 200 and < 300;

        if (success && status == "success" && id is not null && (code is null || code == SuccessCode))
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        var serverError = httpStatus >= 500 || code is "BSNG-4000" or "BSNG-4001" or "BSNG-5000" or "BSNG-5001";
        // Documented error envelopes state the message was neither sent nor charged.
        if (httpStatus >= 400 && status == "error" && code is not null && code != SuccessCode && id is null)
        {
            if (serverError)
                return Uncertain(provider, null, code, transient: true);
            // A duplicate means an identical message was already sent within the last minute:
            // report it as possibly accepted so failover cannot deliver it a second time.
            if (code == "BSNG-2012")
                return Uncertain(provider, null, code, transient: false);
            var rateLimited = httpStatus == 429 || code == "BSNG-4003";
            return SmsSendResult.Failed(provider, code, "BulkSMSNigeria rejected the SMS request.", isTransient: rateLimited);
        }

        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, id, code ?? httpCode, transient: true);
        // A 4xx refuses the request. A 3xx is uncertain: redirects are not followed, but the endpoint
        // may have processed the POST before redirecting.
        if (id is null && httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, code ?? httpCode, "BulkSMSNigeria rejected the SMS request.");
        return Uncertain(provider, id, success ? code : httpCode, transient: false);
    }

    private static string? ProviderCode(string? code) =>
        code is { Length: 9 } && code.StartsWith("BSNG-", StringComparison.Ordinal) && code[5..].All(char.IsAsciiDigit)
            ? code
            : null;

    private static SmsSendResult Uncertain(string provider, string? id, string? code, bool transient) => new()
    {
        Provider = provider,
        ProviderMessageId = id,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "BulkSMSNigeria acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
