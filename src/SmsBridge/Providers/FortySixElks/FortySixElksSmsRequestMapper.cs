using System.Net.Http.Headers;
using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.FortySixElks;

internal static class FortySixElksSmsRequestMapper
{
    internal const string Endpoint = "https://api.46elks.com/a1/sms";

    /// <summary>A text sender ID: a letter followed by letters or digits, 11 characters at most.</summary>
    internal static bool ValidAlphanumericSender(string sender) =>
        sender.Length is >= 1 and <= 11 && char.IsAsciiLetter(sender[0]) && sender.All(char.IsAsciiLetterOrDigit);

    /// <summary>An E.164 number: '+', a non-zero digit, then up to 14 more digits.</summary>
    internal static bool ValidE164(string? number) =>
        number is { Length: >= 3 and <= 16 } && number[0] == '+' && number[1] is >= '1' and <= '9' &&
        number.Skip(1).All(char.IsAsciiDigit);

    internal static bool ValidSender(string? sender) =>
        !string.IsNullOrEmpty(sender) && (ValidAlphanumericSender(sender) || ValidE164(sender));

    internal static IEnumerable<KeyValuePair<string, string>> ToFormFields(
        SmsMessage message, FortySixElksOptions options, string sender)
    {
        yield return new("from", sender);
        yield return new("to", message.To);
        yield return new("message", message.Body);
        if (!string.IsNullOrWhiteSpace(options.CallbackUrl))
            yield return new("whendelivered", options.CallbackUrl);
    }

    internal static HttpRequestMessage CreateRequest(SmsMessage message, FortySixElksOptions options, string sender)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new FormUrlEncodedContent(ToFormFields(message, options, sender))
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.ApiUsername}:{options.ApiPassword}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        return request;
    }
}
