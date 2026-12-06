using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Gupshup;

internal static class GupshupSmsResponseMapper
{
    internal static SmsSendResult FromResponse(string providerName, string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var response = document.RootElement.Field("response");
            var status = response.Text("status");

            // Gupshup's examples capitalise the status ("Success") while other accounts return it lowercase.
            if (string.Equals(status, "error", StringComparison.OrdinalIgnoreCase))
            {
                // On an error the "id" field carries Gupshup's numeric error code, not a message ID.
                var code = response.Identifier("id") is { } id && id.All(char.IsAsciiDigit) ? id : "error";
                return SmsSendResult.Failed(providerName, code, "Gupshup rejected the message.");
            }

            if (string.Equals(status, "success", StringComparison.OrdinalIgnoreCase) &&
                response.Identifier("id") is { } messageId)
            {
                return SmsSendResult.Succeeded(providerName, messageId, SmsDeliveryStatus.Accepted);
            }
        }
        catch (JsonException)
        {
            // An unreadable acknowledgement can still follow an accepted send.
        }

        return ProviderResponseFailures.InvalidSuccessResponse(providerName, "Gupshup");
    }

    internal static SmsSendResult FromHttpError(string providerName, int status)
    {
        var ambiguous = status == 408 || status >= 500;
        return SmsSendResult.Failed(providerName, status.ToString(CultureInfo.InvariantCulture),
            $"Gupshup returned HTTP {status}.", isTransient: ambiguous || status == 429,
            mayHaveBeenAccepted: ambiguous);
    }
}
