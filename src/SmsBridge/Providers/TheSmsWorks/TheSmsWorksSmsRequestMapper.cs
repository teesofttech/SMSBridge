using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.TheSmsWorks;

internal static class TheSmsWorksSmsRequestMapper
{
    internal const string Endpoint = "https://api.thesmsworks.co.uk/v1/message/send";

    /// <summary>International digits without '+' or '00' (the API rejects both), at most 15 digits.</summary>
    internal static bool TryDestination(string? value, out string destination)
    {
        var digits = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        destination = digits;
        return digits.Length is >= 7 and <= 15 && digits[0] != '0' && digits.All(char.IsAsciiDigit);
    }

    /// <summary>3–11 letters/digits including a letter (no spaces), or 3–15 digits.</summary>
    internal static bool ValidSender(string? sender) =>
        sender is not null && sender.All(char.IsAsciiLetterOrDigit) &&
        (sender.Any(char.IsAsciiLetter) ? sender.Length is >= 3 and <= 11 : sender.Length is >= 3 and <= 15);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, TheSmsWorksOptions options, string sender, string destination)
    {
        var payload = new Dictionary<string, string>
        {
            ["sender"] = sender,
            ["destination"] = destination,
            ["content"] = message.Body
        };
        if (!string.IsNullOrWhiteSpace(options.DeliveryReportUrl))
            payload["deliveryreporturl"] = options.DeliveryReportUrl;
        var request = JsonSmsSender.CreateRequest(Endpoint, payload);
        // The documented header value is the token itself (dashboard tokens carry their own "JWT" prefix).
        request.Headers.TryAddWithoutValidation("Authorization", options.JwtToken);
        return request;
    }
}
