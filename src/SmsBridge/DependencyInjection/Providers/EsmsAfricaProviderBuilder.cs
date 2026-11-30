using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.EsmsAfrica;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for eSMS Africa outbound SMS.</summary>
public static class EsmsAfricaProviderBuilder
{
    public static SmsBridgeBuilder UseEsmsAfrica(this SmsBridgeBuilder builder, string name,
        Action<EsmsAfricaProviderConfig> configure)
    {
        var config = new EsmsAfricaProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey) || config.ApiKey.Any(char.IsWhiteSpace))
            throw new SmsBridgeException($"eSMS Africa provider '{name}' requires ApiKey without the Bearer prefix.");

        var options = new EsmsAfricaOptions
        {
            ApiKey = config.ApiKey,
            From = config.From
        };
        builder.Services.AddHttpClient(HttpClientNames.EsmsAfrica)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new EsmsAfricaProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class EsmsAfricaProviderConfig
{
    public string? ApiKey { get; set; }
    public string? From { get; set; }
}
