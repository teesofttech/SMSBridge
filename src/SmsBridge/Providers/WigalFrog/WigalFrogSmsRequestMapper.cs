using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.WigalFrog;

internal static class WigalFrogSmsRequestMapper
{
    internal static string? GhanaDestination(string value)
    {
        // The V3 send examples use the ten-digit Ghana national format.
        if (value.StartsWith("+233", StringComparison.Ordinal))
            value = "0" + value[4..];
        else if (value.StartsWith("233", StringComparison.Ordinal) && value.Length == 12)
            value = "0" + value[3..];

        return value.Length == 10 && value[0] == '0' && value.All(char.IsAsciiDigit)
            ? value : null;
    }

    internal static HttpRequestMessage CreateRequest(SmsMessage message, WigalFrogOptions options,
        string destination, string messageId)
    {
        var request = JsonSmsSender.CreateRequest("https://frogapi.wigal.com.gh/api/v3/sms/send", new
        {
            senderid = string.IsNullOrWhiteSpace(message.From) ? options.SenderId : message.From,
            destinations = new[] { new { destination, msgid = messageId } },
            message = message.Body,
            smstype = "text"
        });
        request.Headers.Add("API-KEY", options.ApiKey);
        request.Headers.Add("USERNAME", options.Username);
        return request;
    }
}
