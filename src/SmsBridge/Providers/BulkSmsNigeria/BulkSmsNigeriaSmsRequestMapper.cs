using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.BulkSmsNigeria;

internal static class BulkSmsNigeriaSmsRequestMapper
{
    internal const string ProductionEndpoint = "https://www.bulksmsnigeria.com/api/v2/sms";
    internal const string SandboxEndpoint = "https://www.bulksmsnigeria.com/api/sandbox/v2/sms";

    internal static readonly IReadOnlySet<string> Gateways =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "direct-refund", "international", "corporate", "direct-corporate", "otp" };

    /// <summary>International digits with an optional leading '+', no leading zero, at most 15 digits.</summary>
    internal static bool TryRecipient(string? value, out string recipient)
    {
        var digits = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        recipient = digits;
        return digits.Length is >= 7 and <= 15 && digits[0] != '0' && digits.All(char.IsAsciiDigit);
    }

    internal static bool ValidSender(string? sender) =>
        !string.IsNullOrWhiteSpace(sender) && sender.Length <= 11 && sender == sender.Trim() && !sender.Any(char.IsControl);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, BulkSmsNigeriaOptions options, string sender, string recipient)
    {
        var payload = new Dictionary<string, object>
        {
            ["from"] = sender,
            ["to"] = recipient,
            ["body"] = message.Body
        };
        // With unicode=false (the provider default) BulkSMSNigeria flattens curly quotes, dashes and
        // accented letters (even GSM-7 ones such as é) and strips emoji, so any non-ASCII text opts in.
        if (!message.Body.All(char.IsAscii))
            payload["unicode"] = true;
        if (!string.IsNullOrWhiteSpace(options.Gateway))
            payload["gateway"] = options.Gateway;
        if (!string.IsNullOrWhiteSpace(options.CallbackUrl))
            payload["callback_url"] = options.CallbackUrl;
        var request = JsonSmsSender.CreateRequest(options.UseSandbox ? SandboxEndpoint : ProductionEndpoint, payload);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", options.ApiToken);
        return request;
    }
}
