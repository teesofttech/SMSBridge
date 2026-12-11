using System.Net.Http.Headers;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.SmsPortal;

internal static class SmsPortalSmsRequestMapper
{
    internal static HttpRequestMessage CreateRequest(SmsMessage message, SmsPortalOptions options, string scheme, string token)
    {
        var item = new Dictionary<string, string>
        {
            ["destination"] = message.To.TrimStart('+'),
            ["content"] = message.Body
        };
        if (message.Metadata?.TryGetValue("customerId", out var customerId) == true)
            item["customerId"] = customerId;
        var request = JsonSmsSender.CreateRequest("https://rest.smsportal.com/v3/BulkMessages", new
        {
            sendOptions = new { senderId = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From },
            messages = new[] { item }
        });
        request.Headers.Authorization = new AuthenticationHeaderValue(scheme, token);
        return request;
    }
}
