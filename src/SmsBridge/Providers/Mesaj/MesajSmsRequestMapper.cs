using System.Net.Http.Headers;
using System.Net.Http.Json;
using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.Mesaj;

internal static class MesajSmsRequestMapper
{
    internal static HttpRequestMessage CreateRequest(SmsMessage message, MesajOptions options)
    {
        var payload = new
        {
            data = new[]
            {
                new
                {
                    shortCode = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From,
                    message = message.Body,
                    type = options.MessageType == MesajMessageType.Transactional ? "TRANSACTIONAL" : "PROMOTIONAL",
                    recipients = new[] { message.To.TrimStart('+') }
                }
            }
        };

        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.mesaj.cloud:25274/client/sms/send/bulk")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }
}
