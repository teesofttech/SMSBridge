using System.Net.Http.Headers;
using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.KudiSms;

internal static class KudiSmsRequestMapper
{
    internal static HttpRequestMessage CreateRequest(SmsMessage message, KudiSmsOptions options, string recipient)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(options.ApiKey), "token" },
            { new StringContent(string.IsNullOrWhiteSpace(message.From) ? options.From : message.From), "senderID" },
            { new StringContent(recipient), "recipients" },
            { new StringContent(message.Body), "message" }
        };
        var request = new HttpRequestMessage(HttpMethod.Post, "https://my.kudisms.net/api/corporate")
        {
            Content = form
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }
}
