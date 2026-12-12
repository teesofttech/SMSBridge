using System.Globalization;
using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.GatewayApi;

internal static class GatewayApiSmsRequestMapper
{
    internal static bool TryRecipient(string value, out long recipient)
    {
        var digits = value.StartsWith('+') ? value[1..] : value;
        recipient = 0;
        return digits.Length is > 0 and <= 15 && digits[0] != '0' && digits.All(char.IsAsciiDigit) &&
            long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out recipient) && recipient > 1000;
    }

    internal static bool ValidSender(string sender) =>
        !string.IsNullOrWhiteSpace(sender) && sender.EnumerateRunes().Count() is >= 3 and <= 18;

    internal static HttpRequestMessage CreateRequest(SmsMessage message, GatewayApiOptions options, string sender, long recipient)
    {
        var payload = new Dictionary<string, object>
        {
            ["sender"] = sender,
            ["message"] = message.Body,
            ["recipient"] = recipient
        };
        if (message.Metadata?.TryGetValue("GatewayApi.Reference", out var reference) == true &&
            !string.IsNullOrWhiteSpace(reference))
            payload["reference"] = reference;
        return JsonSmsSender.CreateRequest(options.BaseUrl.TrimEnd('/') + "/mobile/single", payload);
    }
}
