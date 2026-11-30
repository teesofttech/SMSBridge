using System.Net.Http.Headers;
using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.Jusibe;

internal static class JusibeSmsRequestMapper
{
    internal static HttpRequestMessage CreateRequest(SmsMessage message, JusibeOptions options)
    {
        var recipient = message.To;
        if (recipient.Length == 14 && recipient.StartsWith("+234", StringComparison.Ordinal))
            recipient = "0" + recipient[4..];

        var fields = new Dictionary<string, string>
        {
            ["to"] = recipient,
            ["from"] = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From,
            ["message"] = message.Body
        };
        var request = new HttpRequestMessage(HttpMethod.Post, "https://jusibe.com/smsapi/send_sms")
        {
            Content = new FormUrlEncodedContent(fields)
        };
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.PublicKey}:{options.AccessToken}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }
}
