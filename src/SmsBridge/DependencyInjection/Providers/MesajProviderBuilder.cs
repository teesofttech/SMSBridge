using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Mesaj;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Mesaj outbound SMS.</summary>
public static class MesajProviderBuilder
{
    public static SmsBridgeBuilder UseMesaj(this SmsBridgeBuilder builder, string name,
        Action<MesajProviderConfig> configure)
    {
        var config = new MesajProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey) || config.ApiKey.Any(char.IsWhiteSpace))
            throw new SmsBridgeException($"Mesaj provider '{name}' requires an API key without the Bearer prefix.");
        if (string.IsNullOrWhiteSpace(config.From))
            throw new SmsBridgeException($"Mesaj provider '{name}' requires a sender ID.");
        if (config.MessageType is not { } messageType || !Enum.IsDefined(messageType))
            throw new SmsBridgeException($"Mesaj provider '{name}' requires a Transactional or Promotional message type.");

        var options = new MesajOptions { ApiKey = config.ApiKey, From = config.From, MessageType = messageType };
        builder.Services.AddHttpClient(HttpClientNames.Mesaj)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new MesajSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class MesajProviderConfig
{
    public string? ApiKey { get; set; }
    public string? From { get; set; }
    public MesajMessageType? MessageType { get; set; }
}
