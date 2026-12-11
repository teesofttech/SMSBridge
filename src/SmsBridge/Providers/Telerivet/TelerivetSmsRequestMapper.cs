using System.Net.Http.Headers;
using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Telerivet;

internal static class TelerivetSmsRequestMapper
{
    internal static string SendUrl(string projectId) =>
        $"https://api.telerivet.com/v1/projects/{Uri.EscapeDataString(projectId)}/messages/send";

    internal static HttpRequestMessage CreateRequest(SmsMessage message, TelerivetOptions options)
    {
        var payload = new Dictionary<string, string>
        {
            // An explicit type keeps chat-app routes from sending a non-SMS message.
            ["message_type"] = "sms",
            ["to_number"] = message.To,
            ["content"] = message.Body
        };
        if (options.RouteId is not null)
            payload["route_id"] = options.RouteId;

        var request = JsonSmsSender.CreateRequest(SendUrl(options.ProjectId), payload);
        // The key stays in the Authorization header, never in the api_key query parameter.
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes(options.ApiKey + ":")));
        return request;
    }

    internal static bool IsSingleRecipient(string to)
    {
        var digits = to.StartsWith('+') ? to[1..] : to;
        return digits.Length is >= 3 and <= 15 && digits.All(char.IsAsciiDigit);
    }
}
