using System.Net.Http.Headers;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Sendozi;

internal static class SendoziSmsRequestMapper
{
    internal const string Endpoint = "https://api.sendozi.com/v1/sms/send";
    internal const int MaxSenderLength = 11;
    internal static readonly string[] Routes = ["transactional", "promotional"];
    private static readonly string[] MobilePrefixes = ["70", "71", "80", "81", "90", "91"];

    /// <summary>
    /// A Nigerian mobile number as +234 plus ten digits on the 070, 071, 080, 081, 090 or 091
    /// ranges. 0700 and 0800 numbers are documented as invalid.
    /// </summary>
    internal static bool TryRecipient(string? value, out string recipient)
    {
        var digits = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        recipient = "+" + digits;
        if (digits.Length != 13 || !digits.StartsWith("234", StringComparison.Ordinal) || !digits.All(char.IsAsciiDigit))
            return false;
        var prefix = digits[3..5];
        return MobilePrefixes.Contains(prefix) && !(prefix is "70" or "80" && digits[5] == '0');
    }

    internal static bool ValidSender(string? sender) =>
        !string.IsNullOrWhiteSpace(sender) && sender.Length <= MaxSenderLength &&
        sender == sender.Trim() && !sender.Any(char.IsControl);

    internal static bool ValidApiKey(string? key) =>
        !string.IsNullOrEmpty(key) && key.All(c => c is > ' ' and < '\u007f');

    internal static HttpRequestMessage CreateRequest(SmsMessage message, SendoziOptions options, string sender, string recipient)
    {
        var request = JsonSmsSender.CreateRequest(Endpoint, new Dictionary<string, string>
        {
            ["sender"] = sender,
            ["recipient"] = recipient,
            ["message"] = message.Body,
            ["route"] = options.Route
        });
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        // Required for transactional sends and recommended on every send; a fresh key per attempt.
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        return request;
    }
}
