using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Textbelt;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Textbelt outbound SMS.</summary>
public static class TextbeltProviderBuilder
{
    public static SmsBridgeBuilder UseTextbelt(this SmsBridgeBuilder builder, string name,
        Action<TextbeltProviderConfig> configure)
    {
        var config = new TextbeltProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey))
            throw new SmsBridgeException($"Textbelt provider '{name}' requires an API key.");

        var options = new TextbeltOptions { ApiKey = config.ApiKey, Sender = config.Sender };
        builder.Services.AddHttpClient(HttpClientNames.Textbelt)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new TextbeltSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class TextbeltProviderConfig
{
    public string? ApiKey { get; set; }
    public string? Sender { get; set; }
}
