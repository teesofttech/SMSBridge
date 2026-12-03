using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Cequens;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for CEQUENS outbound SMS.</summary>
public static class CequensProviderBuilder
{
    public static SmsBridgeBuilder UseCequens(this SmsBridgeBuilder builder, string name,
        Action<CequensProviderConfig> configure)
    {
        var config = new CequensProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.ApiToken) || config.ApiToken.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
            throw new SmsBridgeException($"Cequens provider '{name}' requires a valid bearer token.");
        if (string.IsNullOrWhiteSpace(config.From) || config.From.Any(char.IsControl))
            throw new SmsBridgeException($"Cequens provider '{name}' requires a valid sender.");
        var options = new CequensOptions { ApiToken = config.ApiToken, From = config.From };
        builder.Services.AddHttpClient(HttpClientNames.Cequens)
            .RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new CequensSmsProvider(name, options,
            services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class CequensProviderConfig
{
    public string? ApiToken { get; set; }
    public string? From { get; set; }
}
