using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.MultiTexter;

internal static class MultiTexterSmsRequestMapper
{
    // The email/password variant. /v2/app/sendsms is the Bearer-token variant, not an alias.
    internal const string Endpoint = "https://app.multitexter.com/v2/app/sms";

    /// <summary>International digits with an optional leading '+', no leading zero, at most 15 digits.</summary>
    internal static bool TryRecipient(string? value, out string recipient)
    {
        var digits = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        recipient = digits;
        return digits.Length is >= 7 and <= 15 && digits[0] != '0' && digits.All(char.IsAsciiDigit);
    }

    internal static bool ValidSender(string? sender) =>
        !string.IsNullOrWhiteSpace(sender) && sender.Length <= 11 && sender == sender.Trim() && !sender.Any(char.IsControl);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, MultiTexterOptions options, string sender, string recipient) =>
        JsonSmsSender.CreateRequest(Endpoint, new Dictionary<string, string>
        {
            ["email"] = options.Email,
            ["password"] = options.Password,
            ["message"] = message.Body,
            ["sender_name"] = sender,
            ["recipients"] = recipient,
            ["forcednd"] = options.ForceDndDelivery ? "1" : "0"
        });
}
