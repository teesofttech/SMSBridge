using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Kaleyra;

internal static class KaleyraSmsRequestMapper
{
    internal static bool IsE164(string? value) => value is { Length: >= 3 and <= 16 } && value[0] == '+' &&
        value[1] is >= '1' and <= '9' && value[2..].All(char.IsAsciiDigit);
    internal static HttpRequestMessage CreateRequest(SmsMessage message, KaleyraOptions options, string sender)
    {
        var host = options.Region switch
        {
            KaleyraRegion.India => "api.in.kaleyra.io",
            KaleyraRegion.Singapore => "api.ap.kaleyra.io",
            KaleyraRegion.Europe => "api.eu.kaleyra.io",
            KaleyraRegion.NorthAmerica => "api.na.kaleyra.io",
            _ => throw new SmsBridgeException("Kaleyra requires a supported region.")
        };
        var payload = new Dictionary<string, object>
        {
            ["to"] = message.To, ["sender"] = sender, ["body"] = message.Body,
            ["type"] = options.MessageType, ["unicode"] = "AUTO", ["callback_profile_id"] = options.CallbackProfileId
        };
        if (options.TemplateId is not null) payload["template_id"] = options.TemplateId;
        var request = JsonSmsSender.CreateRequest($"https://{host}/v1/{Uri.EscapeDataString(options.Sid)}/sms", payload);
        request.Headers.Add("api-key", options.ApiKey);
        return request;
    }
}
