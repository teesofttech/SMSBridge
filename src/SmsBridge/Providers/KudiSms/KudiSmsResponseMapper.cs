using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal;

namespace SmsBridge.Providers.KudiSms;

internal static class KudiSmsResponseMapper
{
    internal static SmsSendResult FromResponse(string providerName, string recipient, int httpStatus, string body)
    {
        var httpSuccess = httpStatus is >= 200 and < 300;
        string? providerCode = null;
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var errorCode = ReadString(root, "error_code");
            if (errorCode?.Length == 3 && errorCode.All(char.IsAsciiDigit))
                providerCode = errorCode;

            if (httpSuccess && providerCode == "000" && ReadString(root, "status") == "success")
            {
                var data = ReadString(root, "data");
                var separator = data?.IndexOf('|') ?? -1;
                if (data is not null && separator > 0 && data[..separator] == recipient &&
                    data.LastIndexOf('|') == separator)
                {
                    var messageId = data[(separator + 1)..];
                    if (!string.IsNullOrWhiteSpace(messageId))
                        return SmsSendResult.Succeeded(providerName, messageId);
                }
            }
        }
        catch (JsonException)
        {
            // An unreadable acknowledgement can still follow an accepted send.
        }

        if (!httpSuccess)
        {
            var ambiguous = httpStatus == 408 || httpStatus >= 500 || providerCode is "187" or "401";
            return SmsSendResult.Failed(providerName,
                providerCode is null or "000" ? httpStatus.ToString(CultureInfo.InvariantCulture) : providerCode,
                $"KudiSMS returned HTTP {httpStatus}.", isTransient: ambiguous || httpStatus == 429,
                mayHaveBeenAccepted: ambiguous);
        }

        if (providerCode is not null and not "000")
        {
            var rejected = providerCode is "009" or "100" or "101" or "103" or "104" or "105" or "106"
                or "107" or "108" or "109" or "111" or "114" or "185" or "188" or "300";
            return SmsSendResult.Failed(providerName, providerCode, "KudiSMS reported an SMS failure.",
                mayHaveBeenAccepted: !rejected);
        }

        return ProviderResponseFailures.InvalidSuccessResponse(providerName, "KudiSMS");
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object &&
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
