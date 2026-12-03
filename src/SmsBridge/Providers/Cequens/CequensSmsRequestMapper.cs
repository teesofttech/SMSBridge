using System.Net.Http.Headers;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Cequens;

internal static class CequensSmsRequestMapper
{
    internal static bool IsSingleRecipient(string? value) => value is { Length: >= 3 and <= 16 } &&
        value[0] == '+' && value[1] is >= '1' and <= '9' && value[2..].All(char.IsAsciiDigit);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, CequensOptions options, string sender)
    {
        var request = JsonSmsSender.CreateRequest("https://apis.cequens.com/sms/v1/messages", new
        {
            senderName = sender,
            messageText = message.Body,
            messageType = message.Body.Any(c => c > 127) ? "unicode" : "text",
            recipients = message.To
        });
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiToken);
        return request;
    }
}
