using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.Semaphore;

internal static class SemaphoreSmsRequestMapper
{
    internal const string SendUrl = "https://api.semaphore.co/api/v4/messages";

    internal static HttpRequestMessage CreateRequest(SmsMessage message, SemaphoreOptions options)
    {
        var payload = new Dictionary<string, string>
        {
            ["apikey"] = options.ApiKey,
            ["number"] = message.To,
            ["message"] = message.Body
        };

        var sender = string.IsNullOrWhiteSpace(message.From) ? options.SenderName : message.From;
        if (!string.IsNullOrWhiteSpace(sender))
            payload["sendername"] = sender;

        // The credentials stay in the form body so the API key never reaches a request line or query log.
        return new HttpRequestMessage(HttpMethod.Post, SendUrl)
        {
            Content = new FormUrlEncodedContent(payload)
        };
    }
}
