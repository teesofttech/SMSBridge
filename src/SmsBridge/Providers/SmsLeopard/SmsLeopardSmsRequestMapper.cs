using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Serialization;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.SmsLeopard;

internal static class SmsLeopardSmsRequestMapper
{
    internal const string Endpoint = "https://api.smsleopard.com/v1/sms/send";

    /// <summary>One recipient as digits: the docs ask for the country code without the plus sign.</summary>
    internal static bool TryRecipient(string? value, out string number)
    {
        number = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        return number.Length is >= 9 and <= 15 && number.All(char.IsAsciiDigit);
    }

    /// <summary>A Basic auth credential part: visible ASCII without a colon.</summary>
    internal static bool ValidCredential(string? value) =>
        !string.IsNullOrEmpty(value) && value.All(c => c is > ' ' and < '\u007f' and not ':');

    internal static bool ValidSource(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value == value.Trim() && !value.Any(char.IsControl);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, SmsLeopardOptions options, string source, string number)
    {
        var request = JsonSmsSender.CreateRequest(Endpoint, new Payload(source, message.Body, [new Destination(number)]));
        var credentials = Encoding.UTF8.GetBytes($"{options.ApiKey}:{options.ApiSecret}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(credentials));
        return request;
    }

    private sealed record Payload(
        [property: JsonPropertyName("source")] string Source,
        [property: JsonPropertyName("message")] string Message,
        [property: JsonPropertyName("destination")] Destination[] Destination);

    private sealed record Destination([property: JsonPropertyName("number")] string Number);
}
