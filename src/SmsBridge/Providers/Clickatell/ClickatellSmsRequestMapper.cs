using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Clickatell;

internal static class ClickatellSmsRequestMapper
{
    internal const string Endpoint = "https://platform.clickatell.com/v1/message";

    /// <summary>MSISDN in international format without the leading '+' (e.g. 27821234567).</summary>
    internal static bool TryRecipient(string? value, out string recipient)
    {
        var digits = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        recipient = digits;
        return digits.Length is >= 7 and <= 15 && digits[0] != '0' && digits.All(char.IsAsciiDigit);
    }

    internal static bool ValidFrom(string? from) =>
        !string.IsNullOrWhiteSpace(from) && from == from.Trim() && !from.Any(char.IsControl);

    internal static bool ValidApiKey(string? key) =>
        !string.IsNullOrEmpty(key) && key.All(c => c is > ' ' and < '\u007f');

    internal static HttpRequestMessage CreateRequest(SmsMessage message, ClickatellOptions options, string? from, string recipient)
    {
        var item = new Dictionary<string, object>
        {
            ["channel"] = "sms",
            ["to"] = recipient,
            ["content"] = message.Body
        };
        if (from is not null)
            item["from"] = from;
        var request = JsonSmsSender.CreateRequest(Endpoint, new Dictionary<string, object> { ["messages"] = new[] { item } });
        // The One API security scheme is an apiKey in the Authorization header, without a scheme prefix.
        request.Headers.TryAddWithoutValidation("Authorization", options.ApiKey);
        return request;
    }
}
