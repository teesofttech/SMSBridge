using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.WigalFrog;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Wigal FROG V3 outbound SMS.</summary>
public static class WigalFrogProviderBuilder
{
    public static SmsBridgeBuilder UseWigalFrog(this SmsBridgeBuilder builder, string name,
        Action<WigalFrogProviderConfig> configure)
    {
        var config = new WigalFrogProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey) || config.ApiKey.Any(char.IsControl))
            throw new SmsBridgeException($"Wigal FROG provider '{name}' requires a valid API key.");
        if (string.IsNullOrWhiteSpace(config.Username) || config.Username.Any(char.IsControl))
            throw new SmsBridgeException($"Wigal FROG provider '{name}' requires a valid username.");
        if (string.IsNullOrWhiteSpace(config.SenderId))
            throw new SmsBridgeException($"Wigal FROG provider '{name}' requires an approved sender ID.");

        var options = new WigalFrogOptions
        {
            ApiKey = config.ApiKey, Username = config.Username, SenderId = config.SenderId
        };
        builder.Services.AddHttpClient(HttpClientNames.WigalFrog)
            .RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new WigalFrogSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class WigalFrogProviderConfig
{
    public string? ApiKey { get; set; }
    public string? Username { get; set; }
    public string? SenderId { get; set; }
}
