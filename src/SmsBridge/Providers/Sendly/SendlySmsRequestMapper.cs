using System.Net.Http.Headers;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Sendly;

internal static class SendlySmsRequestMapper
{
    internal const string SendUrl = "https://sendly.ng/api/v1/messages/send";
    internal const string IdempotencyKeyMetadata = "idempotencyKey";

    internal static HttpRequestMessage CreateRequest(SmsMessage message, SendlyOptions options, string idempotencyKey)
    {
        var request = JsonSmsSender.CreateRequest(SendUrl, new
        {
            channel = "sms",
            senderId = string.IsNullOrWhiteSpace(message.From) ? options.SenderId : message.From,
            route = options.Route,
            recipient = message.To,
            content = message.Body
        });
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        return request;
    }

    // A caller-supplied key lets the application retry an ambiguous send without a second message.
    internal static string? ResolveIdempotencyKey(SmsMessage message)
    {
        if (message.Metadata?.TryGetValue(IdempotencyKeyMetadata, out var supplied) != true)
            return Guid.NewGuid().ToString("N");

        return supplied is { Length: > 0 and <= 255 } && supplied.All(c => c is > ' ' and < '\u007f')
            ? supplied
            : null;
    }

    internal static bool IsSingleRecipient(string to)
    {
        var digits = to.StartsWith('+') ? to[1..] : to;
        return digits.Length is >= 7 and <= 15 && digits.All(char.IsAsciiDigit);
    }
}
