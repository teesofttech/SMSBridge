using System.Net.Http.Headers;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.SmsBoosting;

internal static class SmsBoostingSmsRequestMapper
{
    internal const string DefaultBaseUrl = "https://login.smsboosting.com/sms-boot/sms/boosting/v1";
    internal const string SendPath = "/messages/simple";

    /// <summary>The documented recipient format is E.164 digits without the leading plus.</summary>
    internal static bool TryRecipient(string? value, out string recipient)
    {
        var digits = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        recipient = digits;
        return digits.Length is >= 7 and <= 15 && digits[0] != '0' && digits.All(char.IsAsciiDigit);
    }

    internal static string SendUrl(string baseUrl) => baseUrl.TrimEnd('/') + SendPath;

    internal static HttpRequestMessage CreateRequest(SmsMessage message, SmsBoostingOptions options, string recipient)
    {
        var payload = new Dictionary<string, string>
        {
            ["numbers"] = recipient,
            ["content"] = message.Body
        };
        if (!string.IsNullOrWhiteSpace(message.From) || !string.IsNullOrWhiteSpace(options.From))
            payload["from"] = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From!;
        if (!string.IsNullOrWhiteSpace(options.SmsType))
            payload["smstype"] = options.SmsType!;

        var request = JsonSmsSender.CreateRequest(SendUrl(options.BaseUrl), payload);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        return request;
    }
}
