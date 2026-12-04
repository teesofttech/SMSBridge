using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal;

namespace SmsBridge.Providers.Didww;

internal static class DidwwSmsResponseMapper
{
    internal static SmsSendResult FromResponse(string providerName, string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object &&
                data.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(id.GetString()))
            {
                return SmsSendResult.Succeeded(providerName, id.GetString(), SmsDeliveryStatus.Accepted);
            }
        }
        catch (JsonException)
        {
            // An unreadable acknowledgement can still follow an accepted send.
        }

        return ProviderResponseFailures.InvalidSuccessResponse(providerName, "DIDWW");
    }

    internal static SmsSendResult FromHttpError(string providerName, int status)
    {
        var ambiguous = status == 408 || status >= 500;
        return SmsSendResult.Failed(providerName, status.ToString(CultureInfo.InvariantCulture),
            $"DIDWW returned HTTP {status}.", isTransient: ambiguous || status == 429,
            mayHaveBeenAccepted: ambiguous);
    }
}
