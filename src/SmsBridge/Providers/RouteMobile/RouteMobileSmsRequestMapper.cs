using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.RouteMobile;

internal static class RouteMobileSmsRequestMapper
{
    internal static string? Recipient(string? value)
    {
        var number = value?.StartsWith('+') == true ? value[1..] : value;
        return number is { Length: >= 2 and <= 15 } && number[0] is >= '1' and <= '9' && number.All(char.IsAsciiDigit) ? number : null;
    }
    internal static bool ValidSender(string? value) => !string.IsNullOrWhiteSpace(value) &&
        !value.Any(char.IsControl) && value.Length <= (value.All(char.IsAsciiDigit) ? 18 : 11);

    internal static HttpRequestMessage CreateRequest(SmsMessage message, RouteMobileOptions options, string recipient)
    {
        var source = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        // Plain ASCII text uses GSM-compatible type 0; everything else uses the
        // platform's documented type 2 UTF-16BE hexadecimal representation.
        var unicode = message.Body.Any(c => c is < ' ' or > '~' or '`');
        var content = unicode ? Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(message.Body)) : message.Body;
        return JsonSmsSender.CreateRequest("https://api.rmlconnect.net/bulksms/jsonbulksms", new
        {
            request = new[] { new { username = options.Username, password = options.Password,
                source, destination = recipient, type = unicode ? "2" : "0", dlr = "0", message = content } }
        });
    }
}
