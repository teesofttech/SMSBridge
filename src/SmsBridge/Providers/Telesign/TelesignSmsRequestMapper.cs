using System.Net.Http.Headers;
using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Options;

namespace SmsBridge.Providers.Telesign;

internal static class TelesignSmsRequestMapper
{
    internal const string Endpoint = "https://rest-ww.telesign.com/v1/messaging";
    internal const int MaxMessageLength = 1600;
    internal static readonly string[] MessageTypes = ["ARN", "OTP", "MKT"];

    /// <summary>Digits with the country code and no special characters, at most 15 digits.</summary>
    internal static bool TryPhoneNumber(string? value, out string phoneNumber)
    {
        var digits = value is not null && value.StartsWith('+') ? value[1..] : value ?? string.Empty;
        phoneNumber = digits;
        return digits.Length is >= 7 and <= 15 && digits[0] != '0' && digits.All(char.IsAsciiDigit);
    }

    internal static HttpRequestMessage CreateRequest(SmsMessage message, TelesignOptions options, string phoneNumber)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["phone_number"] = phoneNumber,
                ["message"] = message.Body,
                ["message_type"] = options.MessageType
            })
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        // Documented Basic authentication: base64 of the UTF-8 "CustomerID:APIKey".
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.CustomerId}:{options.ApiKey}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        return request;
    }
}
