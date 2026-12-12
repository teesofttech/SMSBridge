using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.TheSmsWorks;

internal static class TheSmsWorksSmsResponseMapper
{
    // Status & Error Codes documented for outbound messaging, checked 12 December 2026.
    private static readonly HashSet<int> DocumentedCodes =
    [
        4001, 4002, 4003, 4004, 4005, 4006, 4007, 4008, 4009, 4010, 4011, 4012,
        4021, 4022, 4031, 4032, 4033, 4034, 4036, 4037, 4041, 5002
    ];

    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var id = body.Text("messageid") ?? body.Text("messageId");
        if (id is not { Length: > 0 and <= 128 } || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            id = null;
        var status = body.Text("status")?.ToUpperInvariant();

        // Sends are documented to answer HTTP 201 with a message ID; the body is otherwise undocumented,
        // so any 2xx with an ID is acceptance unless it names a documented failure status.
        if (httpStatus is >= 200 and < 300 && id is not null)
        {
            switch (status)
            {
                case "SENT":
                    return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Sent);
                case "DELIVERED":
                    return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Delivered);
                case "REJECTED" or "EXPIRED" or "UNDELIVERABLE":
                    return new SmsSendResult
                    {
                        Provider = provider,
                        ProviderMessageId = id,
                        Status = status == "UNDELIVERABLE" ? SmsDeliveryStatus.Undelivered : SmsDeliveryStatus.Failed,
                        ErrorCode = status,
                        ErrorMessage = "The SMS Works reported the message as not deliverable."
                    };
                default:
                    return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
            }
        }

        var code = ReadCode(body.Field("code")) ?? ReadCode(body.Field("errorCode")) ?? httpStatus.ToString(CultureInfo.InvariantCulture);
        // No idempotency or 429 behaviour is documented, so retryable outcomes stay uncertain.
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, id, code, transient: true);
        // A 4xx refuses the request. A 3xx is uncertain: redirects are not followed, but the endpoint
        // may have processed the POST before redirecting.
        if (id is null && httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, code, "The SMS Works rejected the SMS request.");
        return Uncertain(provider, id, httpStatus is >= 200 and < 300 ? null : code, transient: false);
    }

    private static string? ReadCode(JsonElement value)
    {
        var text = value.ValueKind switch
        {
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.String => value.GetString(),
            _ => null
        };
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) &&
            DocumentedCodes.Contains(number) ? number.ToString(CultureInfo.InvariantCulture) : null;
    }

    private static SmsSendResult Uncertain(string provider, string? id, string? code, bool transient) => new()
    {
        Provider = provider,
        ProviderMessageId = id,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "The SMS Works acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
