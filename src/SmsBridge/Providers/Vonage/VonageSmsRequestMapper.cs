using SmsBridge.Abstractions;
using SmsBridge.Internal.Text;
using SmsBridge.Options;

namespace SmsBridge.Providers.Vonage;

internal static class VonageSmsRequestMapper
{
    /// <summary>Builds the form fields for the Vonage SMS API v1.</summary>
    public static IReadOnlyDictionary<string, string> ToFormFields(SmsMessage message, VonageOptions options)
    {
        var fields = new Dictionary<string, string>
        {
            ["from"] = message.From ?? options.From,
            ["to"] = message.To,
            ["text"] = message.Body,
            ["api_key"] = options.ApiKey,
            ["api_secret"] = options.ApiSecret
        };

        if (!Gsm7.IsEncodable(message.Body))
            fields["type"] = "unicode";

        return fields;
    }
}
