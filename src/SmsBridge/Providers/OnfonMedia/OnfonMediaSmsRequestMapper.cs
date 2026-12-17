using System.Text.Json.Serialization;
using SmsBridge.Abstractions;
using SmsBridge.Internal;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.OnfonMedia;

internal static class OnfonMediaSmsRequestMapper
{
    internal const string Endpoint = "https://api.onfonmedia.co.ke/v1/sms/SendBulkSMS";

    /// <summary>One recipient as digits with the country code, such as 254703012012.</summary>
    internal static bool TryRecipient(string? value, out string number)
    {
        number = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        return number.Length is >= 9 and <= 15 && number.All(char.IsAsciiDigit);
    }

    internal static bool ValidCredential(string? value) =>
        !string.IsNullOrEmpty(value) && value.All(c => c is > ' ' and < '\u007f');

    internal static bool ValidSenderId(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value == value.Trim() && !value.Any(char.IsControl);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, OnfonMediaOptions options, string senderId, string number)
    {
        var request = JsonSmsSender.CreateRequest(Endpoint, new Payload(
            senderId, !Gsm7.IsEncodable(message.Body), false, [new MessageParameter(number, message.Body)],
            options.ApiKey, options.ClientId));
        request.Headers.Add("AccessKey", options.AccessKey);
        return request;
    }

    private sealed record Payload(
        [property: JsonPropertyName("SenderId")] string SenderId,
        [property: JsonPropertyName("IsUnicode")] bool IsUnicode,
        [property: JsonPropertyName("IsFlash")] bool IsFlash,
        [property: JsonPropertyName("MessageParameters")] MessageParameter[] MessageParameters,
        [property: JsonPropertyName("ApiKey")] string ApiKey,
        [property: JsonPropertyName("ClientId")] string ClientId);

    private sealed record MessageParameter(
        [property: JsonPropertyName("Number")] string Number,
        [property: JsonPropertyName("Text")] string Text);
}
