using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.CmCom;

internal static class CmComSmsRequestMapper
{
    internal static bool IsE164(string? value) => value is { Length: >= 3 and <= 16 } && value[0] == '+' &&
        value[1] is >= '1' and <= '9' && value[2..].All(char.IsAsciiDigit);
    internal static HttpRequestMessage CreateRequest(SmsMessage message, CmComOptions options, string sender,
        string recipient, string reference)
    {
        var request = JsonSmsSender.CreateRequest("https://gw.messaging.cm.com/v1.0/message", new
        {
            messages = new { msg = new[] { new
            {
                from = sender, to = new[] { new { number = recipient } },
                body = new { type = "auto", content = message.Body },
                allowedChannels = new[] { "SMS" }, reference
            } } }
        });
        request.Headers.Add("X-CM-PRODUCTTOKEN", options.ProductToken);
        return request;
    }
}
