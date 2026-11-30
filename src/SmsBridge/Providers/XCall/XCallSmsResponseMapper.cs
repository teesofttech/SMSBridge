using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal;

namespace SmsBridge.Providers.XCall;

internal static class XCallSmsResponseMapper
{
    internal static SmsSendResult FromResponse(string providerName, string recipient, string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var result = ReadString(root, "result");
            if (result == "ERROR")
                return SmsSendResult.Failed(providerName, "ERROR", "XCall rejected the SMS request.");

            if (result == "OK" && root.TryGetProperty("messages", out var messages) &&
                messages.ValueKind == JsonValueKind.Array)
            {
                var number = recipient.TrimStart('+');
                foreach (var entry in messages.EnumerateArray())
                {
                    if (ReadString(entry, "to")?.TrimStart('+') == number)
                        return FromRecipientResult(providerName, entry);
                }
            }
        }
        catch (JsonException)
        {
            // An unreadable acknowledgement can still follow an accepted send.
        }

        return ProviderResponseFailures.InvalidSuccessResponse(providerName, "XCall");
    }

    internal static SmsSendResult FromHttpError(string providerName, int status)
    {
        var ambiguous = status == 408 || status >= 500;
        return SmsSendResult.Failed(providerName, status.ToString(CultureInfo.InvariantCulture),
            $"XCall returned HTTP {status}.", isTransient: ambiguous || status == 429,
            mayHaveBeenAccepted: ambiguous);
    }

    private static SmsSendResult FromRecipientResult(string providerName, JsonElement message)
    {
        var status = ReadString(message, "status");
        var messageId = ReadString(message, "messageId");
        if (status is "REJECTED" or "EXPIRED")
        {
            return new SmsSendResult
            {
                Provider = providerName,
                ProviderMessageId = messageId,
                Status = status == "EXPIRED" ? SmsDeliveryStatus.Undelivered : SmsDeliveryStatus.Failed,
                ErrorCode = status,
                ErrorMessage = status == "EXPIRED" ? "XCall reported an expired SMS." : "XCall rejected the recipient.",
                MayHaveBeenAccepted = status == "EXPIRED"
            };
        }

        if (!string.IsNullOrWhiteSpace(messageId))
        {
            if (status == "PENDING")
                return SmsSendResult.Succeeded(providerName, messageId, SmsDeliveryStatus.Queued);
            if (status == "DELIVERED")
                return SmsSendResult.Succeeded(providerName, messageId, SmsDeliveryStatus.Delivered);
        }

        return ProviderResponseFailures.InvalidSuccessResponse(providerName, "XCall");
    }

    private static string? ReadString(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
