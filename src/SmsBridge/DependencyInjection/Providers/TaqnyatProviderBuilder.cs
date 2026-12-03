using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Taqnyat;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Taqnyat outbound SMS.</summary>
public static class TaqnyatProviderBuilder
{
    public static SmsBridgeBuilder UseTaqnyat(this SmsBridgeBuilder builder, string name, Action<TaqnyatProviderConfig> configure)
    {
        var config = new TaqnyatProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.BearerToken) || config.BearerToken.Any(char.IsWhiteSpace) || config.BearerToken.Any(char.IsControl))
            throw new SmsBridgeException($"Taqnyat provider '{name}' requires a valid bearer token.");
        if (string.IsNullOrWhiteSpace(config.From) || config.From.Any(char.IsControl))
            throw new SmsBridgeException($"Taqnyat provider '{name}' requires a sender.");
        var options = new TaqnyatOptions { BearerToken = config.BearerToken, From = config.From };
        builder.Services.AddHttpClient(HttpClientNames.Taqnyat).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new TaqnyatSmsProvider(name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class TaqnyatProviderConfig
{
    public string? BearerToken { get; set; }
    public string? From { get; set; }
}
