using System.Net.Http.Headers;
using SmsBridge.Abstractions;
using SmsBridge.Internal;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Eudor;

internal static class EudorSmsRequestMapper
{
    /// <summary>The documented maximum length of <c>ref_id</c>.</summary>
    internal const int ReferenceLength = 15;

    internal static string Endpoint(string baseUrl) => baseUrl.Trim().TrimEnd('/') + "/v1/sms/send";

    /// <summary>
    /// Parses an absolute HTTPS host without credentials, query or fragment and returns it
    /// without surrounding whitespace, a trailing '/' or a trailing /v1 segment.
    /// </summary>
    internal static bool TryNormaliseBaseUrl(string? baseUrl, out string normalised)
    {
        normalised = string.Empty;
        if (!Uri.TryCreate(baseUrl?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            return false;
        normalised = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        // Operations are documented as /v1/…, so a host shared as https://host/v1 is accepted too.
        if (normalised.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
            normalised = normalised[..^3];
        return true;
    }

    /// <summary>International format with the '+' kept, e.g. +2348012345678.</summary>
    internal static bool TryRecipient(string? value, out string recipient)
    {
        var digits = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        recipient = "+" + digits;
        return digits.Length is >= 7 and <= 15 && digits[0] != '0' && digits.All(char.IsAsciiDigit);
    }

    internal static bool ValidSender(string? sender) =>
        !string.IsNullOrWhiteSpace(sender) && sender == sender.Trim() && !sender.Any(char.IsControl);

    internal static bool ValidApiKey(string? key) =>
        !string.IsNullOrEmpty(key) && key.All(c => c is > ' ' and < '\u007f');

    internal static HttpRequestMessage CreateRequest(string endpoint, SmsMessage message, EudorOptions options, string sender, string recipient)
    {
        var request = JsonSmsSender.CreateRequest(endpoint, new Dictionary<string, object>
        {
            // ref_id must be unique per request (a reused one returns 409); 60 random bits per send.
            ["ref_id"] = Guid.NewGuid().ToString("N")[..ReferenceLength],
            ["sender_id"] = sender,
            ["recipient"] = recipient,
            ["message"] = message.Body,
            ["unicode"] = !Gsm7.IsEncodable(message.Body)
        });
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        return request;
    }
}
