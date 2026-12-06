using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.Gupshup;

internal static class GupshupSmsRequestMapper
{
    internal const string SendUrl = "https://enterprise.smsgupshup.com/GatewayAPI/rest";

    internal static HttpRequestMessage CreateRequest(SmsMessage message, GupshupOptions options)
    {
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;

        var payload = new Dictionary<string, string>
        {
            ["method"] = "sendMessage",
            ["send_to"] = FormatRecipient(message.To),
            ["msg"] = message.Body,
            ["msg_type"] = RequiresUnicode(message.Body) ? "Unicode_Text" : "TEXT",
            ["mask"] = sender,
            ["userid"] = options.UserId,
            ["password"] = options.Password,
            ["auth_scheme"] = "PLAIN",
            ["v"] = "1.1",
            ["format"] = "JSON"
        };

        // The credentials stay in the form body so the password never reaches a request line or query log.
        return new HttpRequestMessage(HttpMethod.Post, SendUrl)
        {
            Content = new FormUrlEncodedContent(payload)
        };
    }

    private static string FormatRecipient(string number)
    {
        var digits = number.TrimStart('+');
        if (digits.StartsWith("00", StringComparison.Ordinal) ||
            digits.StartsWith("91", StringComparison.Ordinal) ||
            (number.Length == 10 && number.All(char.IsAsciiDigit)))
            return digits;

        return "00" + digits;
    }

    // Plain TEXT messages cannot carry characters outside Latin-1, such as Devanagari or emoji.
    private static bool RequiresUnicode(string body) => body.Any(character => character > 'ÿ');
}
