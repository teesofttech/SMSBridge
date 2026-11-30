using System.Net.Http.Headers;
using System.Net.Http.Json;
using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.XCall;

internal static class XCallSmsRequestMapper
{
    internal static HttpRequestMessage CreateRequest(SmsMessage message, XCallOptions options)
    {
        var payload = new
        {
            from = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From,
            to = new[] { message.To.TrimStart('+') },
            smsText = message.Body
        };
        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.xcall.com.ng/v3/sms")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", options.AuthToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }
}
