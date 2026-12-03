using System.Net.Http.Headers;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.D7Networks;

internal static class D7NetworksSmsRequestMapper
{
    internal static bool IsSingleRecipient(string? value) => value is { Length: >= 3 and <= 16 } &&
        value[0] == '+' && value[1] is >= '1' and <= '9' && value[2..].All(char.IsAsciiDigit);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, D7NetworksOptions options, string sender)
    {
        var request = JsonSmsSender.CreateRequest("https://api.d7networks.com/messages/v1/send", new
        {
            messages = new[] { new { channel = "sms", recipients = new[] { message.To },
                content = message.Body, msg_type = "text", data_coding = "auto" } },
            message_globals = new { originator = sender }
        });
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiToken);
        return request;
    }
}
