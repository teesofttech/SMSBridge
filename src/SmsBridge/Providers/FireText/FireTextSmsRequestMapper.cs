using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.FireText;

internal static class FireTextSmsRequestMapper
{
    internal const string Endpoint = "https://www.firetext.co.uk/api/sendsms";
    internal const int MaxMessageLength = 612;

    /// <summary>International digits: the docs require removing '+' and leading zeros, at most 15 digits.</summary>
    internal static bool TryRecipient(string? value, out string recipient)
    {
        var digits = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        recipient = digits;
        return digits.Length is >= 7 and <= 15 && digits[0] != '0' && digits.All(char.IsAsciiDigit);
    }

    /// <summary>Documented: "alpha numeric. [A-Z], [a-z], [0-9], Min 3 chars, max 11 chars".</summary>
    internal static bool ValidSender(string? sender) =>
        sender is { Length: >= 3 and <= 11 } && sender.All(char.IsAsciiLetterOrDigit);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, FireTextOptions options, string sender, string recipient)
    {
        // POST keeps the API key and message out of the request line, where GET would place them.
        var fields = new Dictionary<string, string>
        {
            ["apiKey"] = options.ApiKey,
            ["to"] = recipient,
            ["from"] = sender,
            ["message"] = message.Body,
            // 2 = auto-detect: Unicode only when the text needs it (0, the default, is GSM only).
            ["unicode"] = "2"
        };
        return new HttpRequestMessage(HttpMethod.Post, Endpoint) { Content = new FormUrlEncodedContent(fields) };
    }
}
