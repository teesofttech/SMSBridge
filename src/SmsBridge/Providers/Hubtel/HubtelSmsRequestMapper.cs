using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.Hubtel;

internal static class HubtelSmsRequestMapper
{
    internal static HttpRequestMessage CreateRequest(SmsMessage message, HubtelOptions options, string sender)
    {
        var fields = new Dictionary<string, string>
        {
            ["clientid"] = options.ClientId,
            ["clientsecret"] = options.ClientSecret,
            ["from"] = sender,
            ["to"] = message.To.TrimStart('+'),
            ["content"] = message.Body
        };
        var query = string.Join("&", fields.Select(pair => pair.Key + "=" + Uri.EscapeDataString(pair.Value)));
        var request = new HttpRequestMessage(HttpMethod.Get, options.BaseUrl.TrimEnd('/') + "/v1/messages/send?" + query);
        request.Headers.Accept.ParseAdd("application/json");
        return request;
    }
}
