using System.Net.Http.Headers;
using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.SignalWire;

internal static class SignalWireSmsRequestMapper
{
    /// <summary>E.164: '+', a non-zero digit, then up to 14 more digits.</summary>
    internal static bool ValidE164(string? number) =>
        number is { Length: >= 3 and <= 16 } && number[0] == '+' && number[1] is >= '1' and <= '9' &&
        number.Skip(1).All(char.IsAsciiDigit);

    /// <summary>A single DNS label: letters, digits and inner hyphens, at most 63 characters.</summary>
    internal static bool ValidSpaceName(string? space) =>
        space is { Length: >= 1 and <= 63 } && space[0] != '-' && space[^1] != '-' &&
        space.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

    internal static bool ValidProjectId(string? projectId) =>
        projectId is { Length: >= 1 and <= 64 } && projectId.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

    internal static string Endpoint(SignalWireOptions options) =>
        $"https://{options.SpaceName}.signalwire.com/api/laml/2010-04-01/Accounts/{options.ProjectId}/Messages";

    internal static HttpRequestMessage CreateRequest(SmsMessage message, SignalWireOptions options, string sender)
    {
        var fields = new Dictionary<string, string>
        {
            ["To"] = message.To,
            ["From"] = sender,
            ["Body"] = message.Body
        };
        if (!string.IsNullOrWhiteSpace(options.StatusCallbackUrl))
            fields["StatusCallback"] = options.StatusCallbackUrl;
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint(options)) { Content = new FormUrlEncodedContent(fields) };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.ProjectId}:{options.ApiToken}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        return request;
    }
}
