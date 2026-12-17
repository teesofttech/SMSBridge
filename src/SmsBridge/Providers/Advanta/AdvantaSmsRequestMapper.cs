using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Advanta;

internal static class AdvantaSmsRequestMapper
{
    internal const string Endpoint = "https://quicksms.advantasms.com/api/services/sendsms";

    /// <summary>
    /// One recipient as digits, with an optional leading + removed: 254xxxxxxxxx or 07xxxxxxxx in the
    /// documented formats. Commas would address several numbers, so only digits are accepted.
    /// </summary>
    internal static bool TryRecipient(string? value, out string mobile)
    {
        mobile = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        return mobile.Length is >= 9 and <= 15 && mobile.All(char.IsAsciiDigit);
    }

    internal static bool ValidToken(string? value) =>
        !string.IsNullOrEmpty(value) && value.All(c => c is > ' ' and < '\u007f');

    internal static bool ValidShortcode(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value == value.Trim() && !value.Any(char.IsControl);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, AdvantaOptions options, string shortcode, string mobile) =>
        // Advanta authenticates with the API key and partner ID in the body; there is no auth header.
        JsonSmsSender.CreateRequest(Endpoint, new Dictionary<string, string>
        {
            ["apikey"] = options.ApiKey,
            ["partnerID"] = options.PartnerId,
            ["message"] = message.Body,
            ["shortcode"] = shortcode,
            ["mobile"] = mobile
        });
}
