using System.Net.Http.Headers;
using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.BulkSms;

internal static class BulkSmsSmsRequestMapper
{
    internal static bool IsRecipient(string? value) => value is { Length: >= 3 and <= 16 } &&
        value[0] == '+' && value[1] is >= '1' and <= '9' && value[2..].All(char.IsAsciiDigit);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, BulkSmsOptions options)
    {
        var payload = new Dictionary<string, object> { ["to"] = message.To, ["body"] = message.Body };
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (!string.IsNullOrWhiteSpace(sender)) payload["from"] = sender;
        var request = JsonSmsSender.CreateRequest("https://api.bulksms.com/v1/messages?auto-unicode=true", payload);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.TokenId}:{options.TokenSecret}")));
        return request;
    }
}
