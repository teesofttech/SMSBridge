using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Sendchamp;

internal static class SendchampSmsRequestMapper
{
    internal const string Endpoint = "https://api.sendchamp.com/api/v1/sms/send";
    internal static readonly string[] Routes = ["dnd", "non_dnd", "international"];

    /// <summary>International format without '+' (e.g. 2348012345678), at most 15 digits.</summary>
    internal static bool TryRecipient(string? value, out string recipient)
    {
        var digits = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        recipient = digits;
        return digits.Length is >= 7 and <= 15 && digits[0] != '0' && digits.All(char.IsAsciiDigit);
    }

    internal static bool ValidSender(string? sender) =>
        !string.IsNullOrWhiteSpace(sender) && sender == sender.Trim() && !sender.Any(char.IsControl);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, SendchampOptions options, string sender, string recipient)
    {
        var request = JsonSmsSender.CreateRequest(Endpoint, new Dictionary<string, object>
        {
            ["to"] = new[] { recipient },
            ["message"] = message.Body,
            ["sender_name"] = sender,
            ["route"] = options.Route
        });
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", options.ApiKey);
        return request;
    }
}
