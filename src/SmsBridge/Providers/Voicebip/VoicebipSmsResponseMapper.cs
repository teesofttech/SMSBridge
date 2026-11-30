using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal;

namespace SmsBridge.Providers.Voicebip;

internal static class VoicebipSmsResponseMapper
{
    internal static SmsSendResult FromResponse(string providerName, string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var messageId = ReadString(root, "message_id");
            var status = ReadString(root, "status");
            if (status == "failed")
            {
                return new SmsSendResult
                {
                    Provider = providerName,
                    ProviderMessageId = messageId,
                    Status = SmsDeliveryStatus.Failed,
                    ErrorCode = "MESSAGE_FAILED",
                    ErrorMessage = "Voicebip reported an SMS failure.",
                    MayHaveBeenAccepted = true
                };
            }

            var deliveryStatus = status switch
            {
                "queued" => SmsDeliveryStatus.Queued,
                "sent" => SmsDeliveryStatus.Sent,
                "delivered" => SmsDeliveryStatus.Delivered,
                _ => SmsDeliveryStatus.Unknown
            };
            if (deliveryStatus != SmsDeliveryStatus.Unknown)
                return SmsSendResult.Succeeded(providerName, messageId, deliveryStatus);
        }
        catch (JsonException)
        {
            // An unreadable acknowledgement can still follow an accepted send.
        }

        return ProviderResponseFailures.InvalidSuccessResponse(providerName, "Voicebip");
    }

    internal static SmsSendResult FromHttpError(string providerName, int status, string body)
    {
        var errorCode = ReadErrorCode(body);
        if (errorCode == "OPT_OUT_ENFORCED")
            return SmsSendResult.Failed(providerName, errorCode, "The recipient has opted out of Voicebip SMS.");

        var ambiguous = status == 408 || status >= 500;
        return SmsSendResult.Failed(providerName, errorCode ?? status.ToString(CultureInfo.InvariantCulture),
            $"Voicebip returned HTTP {status}.", isTransient: ambiguous || status == 429,
            mayHaveBeenAccepted: ambiguous);
    }

    private static string? ReadErrorCode(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var code = ReadString(document.RootElement, "error_code");
            return code switch
            {
                "UNAUTHENTICATED" or "PERMISSION_DENIED" or "INVALID_ARGUMENT" or "NOT_FOUND" or "RATE_LIMITED"
                    or "QUOTA_EXCEEDED" or "WORKSPACE_BLOCKED" or "INSUFFICIENT_BALANCE" or "WORKSPACE_NOT_FOUND"
                    or "CHANNEL_MISMATCH" or "MESSAGE_FAILED" or "OPT_OUT_ENFORCED" or "UNAVAILABLE" or "INTERNAL"
                    => code,
                _ => null
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object &&
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
