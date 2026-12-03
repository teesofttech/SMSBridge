using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.D7Networks;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for D7 Networks outbound SMS.</summary>
public static class D7NetworksProviderBuilder
{
    public static SmsBridgeBuilder UseD7Networks(this SmsBridgeBuilder builder, string name,
        Action<D7NetworksProviderConfig> configure)
    {
        var config = new D7NetworksProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.ApiToken) || config.ApiToken.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
            throw new SmsBridgeException($"D7 Networks provider '{name}' requires a valid bearer token.");
        if (string.IsNullOrWhiteSpace(config.From) || config.From.Any(char.IsControl))
            throw new SmsBridgeException($"D7 Networks provider '{name}' requires a valid sender.");
        var options = new D7NetworksOptions { ApiToken = config.ApiToken, From = config.From };
        builder.Services.AddHttpClient(HttpClientNames.D7Networks)
            .RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new D7NetworksSmsProvider(name, options,
            services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class D7NetworksProviderConfig
{
    public string? ApiToken { get; set; }
    public string? From { get; set; }
}
