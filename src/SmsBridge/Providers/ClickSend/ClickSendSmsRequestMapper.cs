using System.Net.Http.Headers;
using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.ClickSend;

internal static class ClickSendSmsRequestMapper
{
    internal static bool IsE164(string? value) => value is { Length: >= 3 and <= 16 } && value[0] == '+' &&
        value[1] is >= '1' and <= '9' && value[2..].All(char.IsAsciiDigit);
    internal static HttpRequestMessage CreateRequest(SmsMessage message, ClickSendOptions options, string sender)
    {
        var request = JsonSmsSender.CreateRequest("https://rest.clicksend.com/v3/sms/send", new
        {
            messages = new[] { new { source = "sdk", from = sender, body = message.Body, to = message.To } }
        });
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.Username}:{options.ApiKey}")));
        return request;
    }
}
