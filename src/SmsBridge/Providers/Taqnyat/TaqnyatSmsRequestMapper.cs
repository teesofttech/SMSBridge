using System.Net.Http.Headers;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Taqnyat;

internal static class TaqnyatSmsRequestMapper
{
    internal static string? Recipient(string? value)
    {
        var number = value?.StartsWith('+') == true ? value[1..] : value;
        return number is { Length: >= 2 and <= 15 } && number[0] is >= '1' and <= '9' && number.All(char.IsAsciiDigit) ? number : null;
    }
    internal static HttpRequestMessage CreateRequest(SmsMessage message, TaqnyatOptions options, string recipient)
    {
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        var request = JsonSmsSender.CreateRequest("https://api.taqnyat.sa/v1/messages", new { recipients = new[] { recipient }, body = message.Body, sender });
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.BearerToken);
        return request;
    }
}
