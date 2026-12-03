using System.Net.Http.Headers;
using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Bandwidth;

internal static class BandwidthSmsRequestMapper
{
    internal static bool IsE164(string? value) =>
        value is { Length: >= 3 and <= 16 } && value[0] == '+' &&
        value[1] is >= '1' and <= '9' && value[2..].All(char.IsAsciiDigit);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, BandwidthOptions options, string sender)
    {
        var url = $"https://messaging.bandwidth.com/api/v2/users/{Uri.EscapeDataString(options.AccountId)}/messages";
        var request = JsonSmsSender.CreateRequest(url, new
        {
            from = sender,
            to = new[] { message.To },
            text = message.Body,
            applicationId = options.ApplicationId
        });
        var credentials = Encoding.UTF8.GetBytes($"{options.Username}:{options.Password}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(credentials));
        return request;
    }
}
