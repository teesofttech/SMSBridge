using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Msg91;

internal static class Msg91SmsRequestMapper
{
    internal static bool IsSingleRecipient(string? value) => value is { Length: >= 3 and <= 16 } &&
        value[0] == '+' && value[1] is >= '1' and <= '9' && value[2..].All(char.IsAsciiDigit);

    internal static bool IsVariableName(string? value) => !string.IsNullOrWhiteSpace(value) &&
        value != "mobiles" && (char.IsAsciiLetter(value[0]) || value[0] == '_') &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    internal static HttpRequestMessage CreateRequest(SmsMessage message, Msg91Options options)
    {
        var recipient = new Dictionary<string, string>
        {
            ["mobiles"] = message.To[1..],
            [options.BodyVariable] = message.Body
        };
        var request = JsonSmsSender.CreateRequest("https://control.msg91.com/api/v5/flow", new
        {
            template_id = options.TemplateId,
            recipients = new[] { recipient }
        });
        request.Headers.Add("authkey", options.AuthKey);
        return request;
    }
}
