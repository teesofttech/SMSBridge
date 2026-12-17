using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Orange;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the Orange SMS Africa and Middle East API.</summary>
public static class OrangeProviderBuilder
{
    public static SmsBridgeBuilder UseOrange(this SmsBridgeBuilder builder, string name, Action<OrangeProviderConfig> configure)
    {
        var config = new OrangeProviderConfig();
        configure(config);
        if (!OrangeSmsRequestMapper.ValidCredential(config.ClientId))
            throw new SmsBridgeException($"Orange provider '{name}' requires a ClientId without whitespace.");
        if (!OrangeSmsRequestMapper.ValidCredential(config.ClientSecret))
            throw new SmsBridgeException($"Orange provider '{name}' requires a ClientSecret without whitespace.");
        var sender = OrangeSmsRequestMapper.SenderDigits(config.SenderAddress);
        if (sender is null)
            throw new SmsBridgeException($"Orange provider '{name}' requires the country SenderAddress, such as tel:+2250000.");
        if (config.SenderName is not null && !OrangeSmsRequestMapper.ValidSenderName(config.SenderName))
            throw new SmsBridgeException($"Orange provider '{name}' requires a SenderName of at most 11 letters, digits or spaces.");

        var options = new OrangeOptions
        {
            ClientId = config.ClientId!, ClientSecret = config.ClientSecret!, SenderAddress = sender, SenderName = config.SenderName
        };
        builder.Services.AddHttpClient(HttpClientNames.Orange).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.Services.AddHttpClient(HttpClientNames.OrangeOAuth).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new OrangeSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class OrangeProviderConfig
{
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    /// <summary>The country sender number: tel:+2250000, +2250000 or 2250000.</summary>
    public string? SenderAddress { get; set; }
    /// <summary>Optional approved sender name; Orange uses its default sender when omitted.</summary>
    public string? SenderName { get; set; }
}
