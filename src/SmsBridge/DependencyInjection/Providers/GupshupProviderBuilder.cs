using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Gupshup;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Gupshup Enterprise SMS outbound SMS.</summary>
public static class GupshupProviderBuilder
{
    /// <summary>Registers the Gupshup Enterprise SMS provider.</summary>
    public static SmsBridgeBuilder UseGupshup(this SmsBridgeBuilder builder, string name,
        Action<GupshupProviderConfig> configure)
    {
        var config = new GupshupProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.UserId))
            throw new SmsBridgeException($"Gupshup provider '{name}' requires a user ID.");
        if (string.IsNullOrWhiteSpace(config.Password))
            throw new SmsBridgeException($"Gupshup provider '{name}' requires a password.");
        if (string.IsNullOrWhiteSpace(config.From))
            throw new SmsBridgeException($"Gupshup provider '{name}' requires a sender ID.");

        var options = new GupshupOptions
        {
            UserId = config.UserId,
            Password = config.Password,
            From = config.From
        };
        // The password travels in the form body, so a followed redirect would repost it elsewhere.
        builder.Services.AddHttpClient(HttpClientNames.Gupshup).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new GupshupSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

/// <summary>Mutable configuration object used when calling <c>.UseGupshup()</c>.</summary>
public sealed class GupshupProviderConfig
{
    public string? UserId { get; set; }
    public string? Password { get; set; }
    public string? From { get; set; }
}
