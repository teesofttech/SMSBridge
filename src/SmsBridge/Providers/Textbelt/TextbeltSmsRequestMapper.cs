using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Textbelt;

internal static class TextbeltSmsRequestMapper
{
    internal static HttpRequestMessage CreateRequest(SmsMessage message, TextbeltOptions options)
    {
        var payload = new Dictionary<string, string>
        {
            ["phone"] = message.To,
            ["message"] = message.Body,
            ["key"] = options.ApiKey
        };

        var sender = string.IsNullOrWhiteSpace(message.From) ? options.Sender : message.From;
        if (!string.IsNullOrWhiteSpace(sender))
            payload["sender"] = sender;

        return JsonSmsSender.CreateRequest("https://textbelt.com/text", payload);
    }
}
