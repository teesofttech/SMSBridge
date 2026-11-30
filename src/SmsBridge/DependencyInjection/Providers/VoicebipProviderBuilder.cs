using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Voicebip;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Voicebip outbound SMS.</summary>
public static class VoicebipProviderBuilder
{
    public static SmsBridgeBuilder UseVoicebip(this SmsBridgeBuilder builder, string name,
        Action<VoicebipProviderConfig> configure)
    {
        var config = new VoicebipProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey) || config.ApiKey.Any(char.IsWhiteSpace))
            throw new SmsBridgeException($"Voicebip provider '{name}' requires an API key without the Bearer prefix.");
        if (string.IsNullOrWhiteSpace(config.AgentId))
            throw new SmsBridgeException($"Voicebip provider '{name}' requires an agent ID.");
        if (string.IsNullOrWhiteSpace(config.From))
            throw new SmsBridgeException($"Voicebip provider '{name}' requires an SMS-enabled sender number.");

        var options = new VoicebipOptions { ApiKey = config.ApiKey, AgentId = config.AgentId, From = config.From };
        builder.Services.AddHttpClient(HttpClientNames.Voicebip)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new VoicebipSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class VoicebipProviderConfig
{
    public string? ApiKey { get; set; }
    public string? AgentId { get; set; }
    public string? From { get; set; }
}
