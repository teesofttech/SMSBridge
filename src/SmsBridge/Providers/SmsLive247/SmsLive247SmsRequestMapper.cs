using System.Net.Http.Headers;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.SmsLive247;

internal static class SmsLive247SmsRequestMapper
{
    internal const string Endpoint = "https://api.smslive247.com/api/v5/sms";

    /// <summary>The phone number format is undocumented; international digits without '+' are sent.</summary>
    internal static bool TryRecipient(string? value, out string recipient)
    {
        var digits = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        recipient = digits;
        return digits.Length is >= 7 and <= 15 && digits[0] != '0' && digits.All(char.IsAsciiDigit);
    }

    internal static bool ValidSender(string? sender) =>
        !string.IsNullOrWhiteSpace(sender) && sender == sender.Trim() && !sender.Any(char.IsControl);

    internal static bool ValidApiKey(string? key) =>
        !string.IsNullOrEmpty(key) && key.All(c => c is > ' ' and < '\u007f');

    internal static HttpRequestMessage CreateRequest(SmsMessage message, SmsLive247Options options, string sender, string recipient)
    {
        var request = JsonSmsSender.CreateRequest(Endpoint, new Dictionary<string, string>
        {
            ["senderID"] = sender,
            ["messageText"] = message.Body,
            ["phoneNumber"] = recipient
        });
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        return request;
    }
}
