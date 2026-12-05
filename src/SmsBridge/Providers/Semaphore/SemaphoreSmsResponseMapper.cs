using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Semaphore;

internal static class SemaphoreSmsResponseMapper
{
    internal static SmsSendResult FromResponse(string providerName, string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;

            // Semaphore answers with one record per message. SMSBridge submits a single
            // recipient, so the first record is the one that belongs to this send; a longer
            // body may add records for the extra segments of that same message.
            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0 &&
                root[0].ValueKind == JsonValueKind.Object)
            {
                var record = root[0];
                var status = record.Text("status");

                if (IsRejection(status))
                {
                    return SmsSendResult.Failed(providerName, status!.ToLowerInvariant(),
                        "Semaphore rejected the message.");
                }

                if (record.Identifier("message_id") is { } id)
                    return SmsSendResult.Succeeded(providerName, id, MapStatus(status));
            }
        }
        catch (JsonException)
        {
            // An unreadable acknowledgement can still follow an accepted send.
        }

        return ProviderResponseFailures.InvalidSuccessResponse(providerName, "Semaphore");
    }

    internal static SmsSendResult FromHttpError(string providerName, int status)
    {
        var ambiguous = status == 408 || status >= 500;
        return SmsSendResult.Failed(providerName, status.ToString(CultureInfo.InvariantCulture),
            $"Semaphore returned HTTP {status}.", isTransient: ambiguous || status == 429,
            mayHaveBeenAccepted: ambiguous);
    }

    // Semaphore documents lowercase status values but its own examples capitalise them.
    private static bool IsRejection(string? status) =>
        string.Equals(status, "failed", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "refunded", StringComparison.OrdinalIgnoreCase);

    private static SmsDeliveryStatus MapStatus(string? status) => status?.ToLowerInvariant() switch
    {
        "queued" => SmsDeliveryStatus.Queued,
        "sent" => SmsDeliveryStatus.Sent,
        // "pending" and any status Semaphore adds later are acceptance, not delivery.
        _ => SmsDeliveryStatus.Accepted
    };
}
