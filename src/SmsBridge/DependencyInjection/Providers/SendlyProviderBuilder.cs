using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Sendly;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Sendly (Nigeria) outbound SMS.</summary>
public static class SendlyProviderBuilder
{
    /// <summary>Registers the Sendly provider.</summary>
    public static SmsBridgeBuilder UseSendly(this SmsBridgeBuilder builder, string name,
        Action<SendlyProviderConfig> configure)
    {
        var config = new SendlyProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey))
            throw new SmsBridgeException($"Sendly provider '{name}' requires an API key.");
        if (string.IsNullOrWhiteSpace(config.SenderId))
            throw new SmsBridgeException($"Sendly provider '{name}' requires a sender ID.");
        if (string.IsNullOrWhiteSpace(config.Route))
            throw new SmsBridgeException($"Sendly provider '{name}' requires a route.");
        // The key is a header value; reject characters that would make the Authorization header invalid.
        if (!config.ApiKey.All(c => c is > ' ' and < '\u007f'))
            throw new SmsBridgeException($"Sendly provider '{name}' API key contains invalid characters.");
        if (!config.Route.All(c => char.IsAsciiLetterUpper(c) || c == '_'))
            throw new SmsBridgeException($"Sendly provider '{name}' route must use uppercase letters, such as TRANSACTIONAL.");

        var options = new SendlyOptions
        {
            ApiKey = config.ApiKey,
            SenderId = config.SenderId,
            Route = config.Route
        };
        // Disable redirects so the Bearer key is never replayed to another host.
        builder.Services.AddHttpClient(HttpClientNames.Sendly).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new SendlySmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

/// <summary>Mutable configuration object used when calling <c>.UseSendly()</c>.</summary>
public sealed class SendlyProviderConfig
{
    public string? ApiKey { get; set; }
    public string? SenderId { get; set; }
    public string? Route { get; set; } = "TRANSACTIONAL";
}
