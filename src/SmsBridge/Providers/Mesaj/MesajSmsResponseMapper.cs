using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal;

namespace SmsBridge.Providers.Mesaj;

internal static class MesajSmsResponseMapper
{
    internal static SmsSendResult FromResponse(string providerName, string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            // The live OpenAPI reference and the developer guide document different acknowledgements.
            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() == 1 &&
                root[0].ValueKind == JsonValueKind.Object)
                return FromRecipientResult(providerName, root[0]);

            if (root.ValueKind == JsonValueKind.Object && ReadString(root, "status") == "success")
            {
                var accepted = ReadCount(root, "accepted");
                var rejected = ReadCount(root, "rejected");
                var messageId = ReadString(root, "message_id");
                if (accepted == 1 && rejected == 0)
                    return SmsSendResult.Succeeded(providerName, messageId);
                if (accepted == 0 && rejected == 1)
                {
                    return new SmsSendResult
                    {
                        Provider = providerName,
                        ProviderMessageId = messageId,
                        Status = SmsDeliveryStatus.Failed,
                        ErrorCode = "recipient_rejected",
                        ErrorMessage = "Mesaj rejected the recipient."
                    };
                }
            }
        }
        catch (JsonException)
        {
            // An unreadable acknowledgement can still follow an accepted send.
        }

        return ProviderResponseFailures.InvalidSuccessResponse(providerName, "Mesaj");
    }

    internal static SmsSendResult FromHttpError(string providerName, int status)
    {
        var ambiguous = status == 408 || status >= 500;
        return SmsSendResult.Failed(providerName, status.ToString(CultureInfo.InvariantCulture),
            $"Mesaj returned HTTP {status}.", isTransient: ambiguous || status == 429,
            mayHaveBeenAccepted: ambiguous);
    }

    private static SmsSendResult FromRecipientResult(string providerName, JsonElement result)
    {
        var reference = ReadString(result, "reference");
        var status = ReadString(result, "status");
        if (status == "FAILED")
        {
            var error = ReadString(result, "error");
            var rejected = error is "UNREGISTERED_SENDER_ID" or "ACCOUNT_INACTIVE" or "ACCOUNT_LOCK"
                or "UNAUTHORIZED_API_ACCESS" or "UNAUTHORIZED_IP_ADDRESS" or "MESSAGE_LENGTH_VIOLATION"
                or "INVALID_MOBILE_NUMBERS" or "UNSUPPORTED_MOBILE_NUMBERS"
                or "ACCOUNT_LOCKED_DUE_TO_SPAM_MESSAGE_CONTACT_SUPPORT" or "INVALID_SENDER_ID"
                or "TRANSACTIONAL_ACCOUNT_NOT_ACTIVE" or "INVALID_SCHEDULE_DATE" or "INSUFFICIENT_BALANCE"
                or "NO_ACTIVE_PLAN" or "NO_WALLET" or "ACCOUNT_EXPIRED" or "SPAM_MESSAGE" or "PAYLOAD_ERROR";
            return new SmsSendResult
            {
                Provider = providerName,
                ProviderMessageId = reference,
                Status = SmsDeliveryStatus.Failed,
                ErrorCode = rejected || error is "GATEWAY_ERROR" or "INTERNAL_ERROR" or "DUPLICATE" ? error : "FAILED",
                ErrorMessage = "Mesaj reported an SMS failure.",
                MayHaveBeenAccepted = !rejected
            };
        }

        var deliveryStatus = status switch
        {
            "SENT" => SmsDeliveryStatus.Sent,
            "DELIVERED" => SmsDeliveryStatus.Delivered,
            "PENDING" => SmsDeliveryStatus.Queued,
            _ => SmsDeliveryStatus.Unknown
        };
        return deliveryStatus != SmsDeliveryStatus.Unknown && !string.IsNullOrWhiteSpace(reference)
            ? SmsSendResult.Succeeded(providerName, reference, deliveryStatus)
            : ProviderResponseFailures.InvalidSuccessResponse(providerName, "Mesaj");
    }

    private static int? ReadCount(JsonElement result, string name) =>
        result.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var count) ? count : null;

    private static string? ReadString(JsonElement result, string name) =>
        result.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
