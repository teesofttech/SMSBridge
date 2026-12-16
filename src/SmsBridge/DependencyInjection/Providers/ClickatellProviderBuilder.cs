using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Clickatell;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the Clickatell One API.</summary>
public static class ClickatellProviderBuilder
{
    public static SmsBridgeBuilder UseClickatell(this SmsBridgeBuilder builder, string name, Action<ClickatellProviderConfig> configure)
    {
        var config = new ClickatellProviderConfig();
        configure(config);
        if (!ClickatellSmsRequestMapper.ValidApiKey(config.ApiKey))
            throw new SmsBridgeException($"Clickatell provider '{name}' requires an integration ApiKey without a scheme prefix or whitespace.");
        if (config.From is not null && !ClickatellSmsRequestMapper.ValidFrom(config.From))
            throw new SmsBridgeException($"Clickatell provider '{name}' requires From without surrounding whitespace when set.");

        var options = new ClickatellOptions { ApiKey = config.ApiKey!, From = config.From };
        builder.Services.AddHttpClient(HttpClientNames.Clickatell).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new ClickatellSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class ClickatellProviderConfig
{
    public string? ApiKey { get; set; }
    public string? From { get; set; }
}
