using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Beem;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Beem outbound SMS.</summary>
public static class BeemProviderBuilder
{
    public static SmsBridgeBuilder UseBeem(this SmsBridgeBuilder builder, string name, Action<BeemProviderConfig> configure)
    {
        var config = new BeemProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey) || config.ApiKey.Contains(':'))
            throw new SmsBridgeException($"Beem provider '{name}' requires an API key without a colon.");
        if (string.IsNullOrWhiteSpace(config.SecretKey))
            throw new SmsBridgeException($"Beem provider '{name}' requires an API secret.");
        if (string.IsNullOrWhiteSpace(config.SenderId))
            throw new SmsBridgeException($"Beem provider '{name}' requires an active sender ID.");

        var options = new BeemOptions
        {
            ApiKey = config.ApiKey,
            SecretKey = config.SecretKey,
            SenderId = config.SenderId
        };
        builder.Services.AddHttpClient(HttpClientNames.Beem)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new BeemSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class BeemProviderConfig
{
    public string? ApiKey { get; set; }
    public string? SecretKey { get; set; }
    public string? SenderId { get; set; }
}
