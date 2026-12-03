using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Bandwidth;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Bandwidth Messaging V2 outbound SMS.</summary>
public static class BandwidthProviderBuilder
{
    public static SmsBridgeBuilder UseBandwidth(this SmsBridgeBuilder builder, string name,
        Action<BandwidthProviderConfig> configure)
    {
        var config = new BandwidthProviderConfig();
        configure(config);

        if (config.AccountId is not { Length: 7 } || !config.AccountId.All(char.IsAsciiDigit))
            throw new SmsBridgeException($"Bandwidth provider '{name}' requires a 7-digit account ID for OAuth.");
        if (string.IsNullOrWhiteSpace(config.ClientId) || config.ClientId.Contains(':') ||
            config.ClientId.Any(char.IsControl))
            throw new SmsBridgeException($"Bandwidth provider '{name}' requires a valid OAuth client ID.");
        if (string.IsNullOrWhiteSpace(config.ClientSecret) || config.ClientSecret.Any(char.IsControl))
            throw new SmsBridgeException($"Bandwidth provider '{name}' requires a valid OAuth client secret.");
        if (string.IsNullOrWhiteSpace(config.ApplicationId))
            throw new SmsBridgeException($"Bandwidth provider '{name}' requires an application ID.");
        if (!BandwidthSmsRequestMapper.IsE164(config.From))
            throw new SmsBridgeException($"Bandwidth provider '{name}' requires an E.164 sender number.");

        var options = new BandwidthOptions
        {
            AccountId = config.AccountId, ClientId = config.ClientId, ClientSecret = config.ClientSecret,
            ApplicationId = config.ApplicationId, From = config.From!
        };
        builder.Services.AddHttpClient(HttpClientNames.Bandwidth)
            .RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.Services.AddHttpClient(HttpClientNames.BandwidthOAuth)
            .RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new BandwidthSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class BandwidthProviderConfig
{
    public string? AccountId { get; set; }
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public string? ApplicationId { get; set; }
    public string? From { get; set; }
}
