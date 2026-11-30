using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.CelcomAfrica;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Celcom Africa outbound SMS.</summary>
public static class CelcomAfricaProviderBuilder
{
    public static SmsBridgeBuilder UseCelcomAfrica(this SmsBridgeBuilder builder, string name,
        Action<CelcomAfricaProviderConfig> configure)
    {
        var config = new CelcomAfricaProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey))
            throw new SmsBridgeException($"Celcom Africa provider '{name}' requires an API key.");
        if (string.IsNullOrWhiteSpace(config.PartnerId))
            throw new SmsBridgeException($"Celcom Africa provider '{name}' requires a partner ID.");
        if (string.IsNullOrWhiteSpace(config.From))
            throw new SmsBridgeException($"Celcom Africa provider '{name}' requires an approved sender ID.");

        var options = new CelcomAfricaOptions
        {
            ApiKey = config.ApiKey,
            PartnerId = config.PartnerId,
            From = config.From
        };
        builder.Services.AddHttpClient(HttpClientNames.CelcomAfrica)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new CelcomAfricaProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class CelcomAfricaProviderConfig
{
    public string? ApiKey { get; set; }
    public string? PartnerId { get; set; }
    public string? From { get; set; }
}
