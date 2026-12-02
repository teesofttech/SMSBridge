using System.Net.Http.Headers;
using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Beem;

internal static class BeemSmsRequestMapper
{
    internal static HttpRequestMessage CreateRequest(SmsMessage message, BeemOptions options)
    {
        var destination = message.To.StartsWith('+') ? message.To[1..] : message.To;
        var request = JsonSmsSender.CreateRequest("https://apisms.beem.africa/v1/send", new
        {
            source_addr = string.IsNullOrWhiteSpace(message.From) ? options.SenderId : message.From,
            message = message.Body,
            encoding = 0,
            recipients = new[] { new { recipient_id = 1, dest_addr = destination } }
        });
        var credentials = Encoding.UTF8.GetBytes($"{options.ApiKey}:{options.SecretKey}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(credentials));
        return request;
    }
}
