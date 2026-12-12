using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.SignalWire;

internal static class SignalWireSmsResponseMapper
{
    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var sid = body.Text("sid");
        if (sid is not { Length: > 0 and <= 128 } || !sid.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            sid = null;
        var status = body.Text("status")?.ToLowerInvariant();
        var success = httpStatus is >= 200 and < 300;

        // Create is documented as HTTP 201 with the message resource.
        if (success && sid is not null)
        {
            switch (status)
            {
                case "queued":
                    return SmsSendResult.Succeeded(provider, sid, SmsDeliveryStatus.Queued);
                case "initiated":
                    return SmsSendResult.Succeeded(provider, sid, SmsDeliveryStatus.Accepted);
                case "sending" or "sent":
                    return SmsSendResult.Succeeded(provider, sid, SmsDeliveryStatus.Sent);
                case "delivered":
                    return SmsSendResult.Succeeded(provider, sid, SmsDeliveryStatus.Delivered);
                case "failed" or "undelivered":
                    // "failed: SignalWire could not send the message"; undelivered is a carrier refusal.
                    return new SmsSendResult
                    {
                        Provider = provider,
                        ProviderMessageId = sid,
                        Status = status == "failed" ? SmsDeliveryStatus.Failed : SmsDeliveryStatus.Undelivered,
                        ErrorCode = ReadCode(body.Field("error_code")) ?? status,
                        ErrorMessage = "SignalWire reported the message as not sent."
                    };
                case "receiving" or "received":
                    break; // Inbound statuses are contradictory for an outbound create.
                default:
                    // A created resource with a sid but an undocumented or missing status.
                    return SmsSendResult.Succeeded(provider, sid, SmsDeliveryStatus.Accepted);
            }
        }

        var httpCode = httpStatus.ToString(CultureInfo.InvariantCulture);
        var code = ReadCode(body.Field("code"));
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, sid, httpCode, transient: true);
        // A 4xx refuses the request. A 3xx is uncertain: redirects are not followed, but the endpoint
        // may have processed the POST before redirecting.
        if (sid is null && httpStatus is >= 400 and < 500)
        {
            // 20429: "too many requests or throughput was exceeded" refuses this request without sending it.
            return SmsSendResult.Failed(provider, code ?? httpCode, "SignalWire rejected the SMS request.",
                isTransient: code == "20429");
        }
        return Uncertain(provider, sid, success ? null : httpCode, transient: false);
    }

    /// <summary>Error codes are integers in 400 bodies and numeric strings in 422 bodies and resources.</summary>
    private static string? ReadCode(JsonElement value)
    {
        var text = value.ValueKind switch
        {
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.String => value.GetString(),
            _ => null
        };
        return text is { Length: > 0 and <= 10 } && text.All(char.IsAsciiDigit) ? text : null;
    }

    private static SmsSendResult Uncertain(string provider, string? id, string? code, bool transient) => new()
    {
        Provider = provider,
        ProviderMessageId = id,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "SignalWire acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
