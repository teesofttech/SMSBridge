using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Telerivet;

internal static class TelerivetSmsResponseMapper
{
    internal static SmsSendResult FromResponse(string providerName, string? body)
    {
        if (body is not null)
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;

                var error = root.Field("error");
                if (error.ValueKind == JsonValueKind.Object)
                {
                    return SmsSendResult.Failed(providerName, SafeCode(error.Text("code")) ?? "send_failed",
                        "Telerivet rejected the message.");
                }

                var status = root.Text("status");
                // With Message Review enabled, the send is held as a scheduled message awaiting approval.
                if (status == "pending_review")
                {
                    return root.Identifier("scheduled_message_id") is { } scheduledId
                        ? SmsSendResult.Succeeded(providerName, scheduledId, SmsDeliveryStatus.Accepted)
                        : ProviderResponseFailures.InvalidSuccessResponse(providerName, "Telerivet");
                }

                if (status is "failed" or "cancelled" or "not_delivered")
                    return SmsSendResult.Failed(providerName, status, "Telerivet could not send the message.");

                if (!string.IsNullOrWhiteSpace(status) && root.Identifier("id") is { } id)
                    return SmsSendResult.Succeeded(providerName, id, MapStatus(status));
            }
            catch (JsonException)
            {
                // An unreadable acknowledgement can still follow an accepted send.
            }
        }

        return ProviderResponseFailures.InvalidSuccessResponse(providerName, "Telerivet");
    }

    internal static SmsSendResult FromHttpError(string providerName, int status, string? body)
    {
        // 502 is documented without a JSON body; 500, 502 and 503 may follow an accepted send.
        var ambiguous = status == 408 || status >= 500;
        return SmsSendResult.Failed(providerName,
            ReadErrorCode(body) ?? status.ToString(CultureInfo.InvariantCulture),
            $"Telerivet returned HTTP {status}.", isTransient: ambiguous || status == 429,
            mayHaveBeenAccepted: ambiguous);
    }

    private static string? ReadErrorCode(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;
        try
        {
            using var document = JsonDocument.Parse(body);
            return SafeCode(document.RootElement.Field("error").Text("code"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Only code-shaped values reach diagnostics; error messages and params can quote request data.
    private static string? SafeCode(string? code) =>
        code is { Length: > 0 and <= 64 } && char.IsAsciiLetterLower(code[0]) &&
        code.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_')
            ? code
            : null;

    private static SmsDeliveryStatus MapStatus(string status) => status switch
    {
        "sent" => SmsDeliveryStatus.Sent,
        "delivered" => SmsDeliveryStatus.Delivered,
        // failed_queued: the first attempt failed and Telerivet will retry, so the message is still queued.
        "queued" or "failed_queued" => SmsDeliveryStatus.Queued,
        _ => SmsDeliveryStatus.Accepted
    };
}
