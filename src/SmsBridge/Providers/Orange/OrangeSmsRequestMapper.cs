using System.Net.Http.Headers;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Orange;

internal static class OrangeSmsRequestMapper
{
    internal const string TokenUrl = "https://api.orange.com/oauth/v3/token";
    private const string OutboundBase = "https://api.orange.com/smsmessaging/v1/outbound/";

    /// <summary>A recipient in international format: + followed by 8 to 15 digits.</summary>
    internal static bool TryRecipient(string? value, out string address)
    {
        address = "tel:" + value;
        return value is { Length: >= 9 and <= 16 } && value[0] == '+' && value.Skip(1).All(char.IsAsciiDigit);
    }

    /// <summary>
    /// Reads the country sender number as tel:+digits, +digits or digits, and returns its digits.
    /// The documented country numbers (tel:+2250000 and so on) have 7 digits.
    /// </summary>
    internal static string? SenderDigits(string? value)
    {
        var text = value?.Trim();
        if (text is null)
            return null;
        if (text.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
            text = text[4..].StartsWith('+') ? text[5..] : null;
        else if (text.StartsWith('+'))
            text = text[1..];
        return text is { Length: >= 4 and <= 15 } && text.All(char.IsAsciiDigit) ? text : null;
    }

    /// <summary>A sender name of at most 11 letters, digits or spaces, with no surrounding spaces.</summary>
    internal static bool ValidSenderName(string? name) =>
        name is { Length: > 0 and <= 11 } && name == name.Trim() &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c == ' ');

    internal static bool ValidCredential(string? value) =>
        !string.IsNullOrEmpty(value) && value.All(c => c is > ' ' and < '\u007f');

    internal static HttpRequestMessage CreateRequest(SmsMessage message, OrangeOptions options, string address,
        string? senderName, string token)
    {
        var request = JsonSmsSender.CreateRequest(
            OutboundBase + "tel%3A%2B" + options.SenderAddress + "/requests",
            new Payload(new OutboundRequest(address, "tel:+" + options.SenderAddress, senderName, new TextMessage(message.Body))));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private sealed record Payload(
        [property: System.Text.Json.Serialization.JsonPropertyName("outboundSMSMessageRequest")] OutboundRequest Request);

    private sealed record OutboundRequest(
        [property: System.Text.Json.Serialization.JsonPropertyName("address")] string Address,
        [property: System.Text.Json.Serialization.JsonPropertyName("senderAddress")] string SenderAddress,
        [property: System.Text.Json.Serialization.JsonPropertyName("senderName"),
                   System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        string? SenderName,
        [property: System.Text.Json.Serialization.JsonPropertyName("outboundSMSTextMessage")] TextMessage Text);

    private sealed record TextMessage(
        [property: System.Text.Json.Serialization.JsonPropertyName("message")] string Message);
}
