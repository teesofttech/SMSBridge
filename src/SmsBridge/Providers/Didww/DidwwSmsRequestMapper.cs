using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.Didww;

internal static class DidwwSmsRequestMapper
{
    internal static HttpRequestMessage CreateRequest(SmsMessage message, DidwwOptions options)
    {
        var source = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        var payload = new
        {
            data = new
            {
                type = "outbound_messages",
                attributes = new
                {
                    destination = StripPlus(message.To),
                    source = StripPlus(source),
                    content = message.Body
                }
            }
        };
        var request = new HttpRequestMessage(HttpMethod.Post, "https://sms-out.didww.com/outbound_messages")
        {
            // An explicit media type stops JsonContent from adding a charset; DIDWW answers 415 to other media types.
            Content = JsonContent.Create(payload, new MediaTypeHeaderValue("application/vnd.api+json"))
        };
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.Username}:{options.Password}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        return request;
    }

    private static string StripPlus(string number) => number.StartsWith('+') ? number[1..] : number;
}
