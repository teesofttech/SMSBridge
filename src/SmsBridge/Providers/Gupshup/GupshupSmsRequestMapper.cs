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
            // Gupshup expects the country code without a leading plus sign.
            ["send_to"] = message.To.TrimStart('+'),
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

    // Plain TEXT messages cannot carry characters outside Latin-1, such as Devanagari or emoji.
    private static bool RequiresUnicode(string body) => body.Any(character => character > 'ÿ');
}
