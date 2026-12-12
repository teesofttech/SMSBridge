using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Hubtel;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Hubtel Quick Send SMS.</summary>
public static class HubtelProviderBuilder
{
    public static SmsBridgeBuilder UseHubtel(this SmsBridgeBuilder builder, string name,
        Action<HubtelProviderConfig> configure)
    {
        var config = new HubtelProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.ClientId) || string.IsNullOrWhiteSpace(config.ClientSecret))
            throw new SmsBridgeException($"Hubtel provider '{name}' requires ClientId and ClientSecret.");
        if (string.IsNullOrWhiteSpace(config.From) || config.From.Length > 11)
            throw new SmsBridgeException($"Hubtel provider '{name}' requires an approved sender of at most 11 characters.");
        if (!Uri.TryCreate(config.BaseUrl, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(url.UserInfo) || !string.IsNullOrEmpty(url.Query) ||
            !string.IsNullOrEmpty(url.Fragment) || url.AbsolutePath != "/")
            throw new SmsBridgeException($"Hubtel provider '{name}' requires an HTTPS BaseUrl without credentials, path, query or fragment.");
        var options = new HubtelOptions
        {
            ClientId = config.ClientId, ClientSecret = config.ClientSecret,
            From = config.From, BaseUrl = url.GetLeftPart(UriPartial.Authority)
        };
        // Credentials, destination and content all appear in the URL.
        builder.Services.AddHttpClient(HttpClientNames.Hubtel).RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new HubtelSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class HubtelProviderConfig
{
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public string? From { get; set; }
    public string BaseUrl { get; set; } = "https://devp-sms03726-api.hubtel.com";
}
