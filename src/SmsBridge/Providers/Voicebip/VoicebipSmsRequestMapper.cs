using System.Net.Http.Headers;
using System.Net.Http.Json;
using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.Voicebip;

internal static class VoicebipSmsRequestMapper
{
    internal static HttpRequestMessage CreateRequest(SmsMessage message, VoicebipOptions options)
    {
        var payload = new
        {
            agent_id = options.AgentId,
            channel = "sms",
            from_number = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From,
            to_number = message.To,
            body = message.Body
        };
        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.voicebip.com/v1/messages")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }
}
