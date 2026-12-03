using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Kaleyra;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Kaleyra regional outbound SMS.</summary>
public static class KaleyraProviderBuilder
{
    public static SmsBridgeBuilder UseKaleyra(this SmsBridgeBuilder builder, string name, Action<KaleyraProviderConfig> configure)
    {
        var config = new KaleyraProviderConfig(); configure(config);
        if (string.IsNullOrWhiteSpace(config.Sid) || !config.Sid.All(char.IsAsciiLetterOrDigit))
            throw new SmsBridgeException($"Kaleyra provider '{name}' requires an alphanumeric SID.");
        if (string.IsNullOrWhiteSpace(config.ApiKey) || config.ApiKey.Any(char.IsControl))
            throw new SmsBridgeException($"Kaleyra provider '{name}' requires an API key.");
        if (string.IsNullOrWhiteSpace(config.From) || config.From.Any(char.IsControl))
            throw new SmsBridgeException($"Kaleyra provider '{name}' requires a sender.");
        if (config.Region is null || !Enum.IsDefined(config.Region.Value))
            throw new SmsBridgeException($"Kaleyra provider '{name}' requires an explicit account region.");
        var validType = config.Region == KaleyraRegion.India
            ? config.MessageType is "OTP" or "TXN" or "TXND" or "MKT"
            : config.MessageType is "OTP" or "DEFAULT";
        if (!validType) throw new SmsBridgeException($"Kaleyra provider '{name}' requires a message type supported by its region.");
        if (string.IsNullOrWhiteSpace(config.CallbackProfileId) || config.CallbackProfileId.Any(char.IsControl))
            throw new SmsBridgeException($"Kaleyra provider '{name}' requires a callback profile ID.");
        if ((config.Region == KaleyraRegion.India || config.TemplateId is not null) &&
            (config.TemplateId is not { Length: >= 12 and <= 30 } || !config.TemplateId.All(char.IsAsciiDigit)))
            throw new SmsBridgeException($"Kaleyra provider '{name}' requires a valid registered template ID for India.");
        var options = new KaleyraOptions { Sid = config.Sid, ApiKey = config.ApiKey, From = config.From,
            Region = config.Region.Value, MessageType = config.MessageType!, CallbackProfileId = config.CallbackProfileId,
            TemplateId = config.TemplateId };
        builder.Services.AddHttpClient(HttpClientNames.Kaleyra).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new KaleyraSmsProvider(name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class KaleyraProviderConfig
{
    public string? Sid { get; set; }
    public string? ApiKey { get; set; }
    public string? From { get; set; }
    public KaleyraRegion? Region { get; set; }
    public string? MessageType { get; set; }
    public string? CallbackProfileId { get; set; }
    public string? TemplateId { get; set; }
}
