using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Advanta;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the Advanta Africa SMS API.</summary>
public static class AdvantaProviderBuilder
{
    public static SmsBridgeBuilder UseAdvanta(this SmsBridgeBuilder builder, string name, Action<AdvantaProviderConfig> configure)
    {
        var config = new AdvantaProviderConfig();
        configure(config);
        if (!AdvantaSmsRequestMapper.ValidToken(config.ApiKey))
            throw new SmsBridgeException($"Advanta provider '{name}' requires an ApiKey without whitespace.");
        if (!AdvantaSmsRequestMapper.ValidToken(config.PartnerId))
            throw new SmsBridgeException($"Advanta provider '{name}' requires a PartnerId without whitespace.");
        if (!AdvantaSmsRequestMapper.ValidShortcode(config.Shortcode))
            throw new SmsBridgeException($"Advanta provider '{name}' requires the assigned Shortcode without surrounding whitespace.");

        var options = new AdvantaOptions { ApiKey = config.ApiKey!, PartnerId = config.PartnerId!, Shortcode = config.Shortcode! };
        builder.Services.AddHttpClient(HttpClientNames.Advanta).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new AdvantaSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class AdvantaProviderConfig
{
    public string? ApiKey { get; set; }
    public string? PartnerId { get; set; }
    /// <summary>The sender ID or shortcode assigned to the account; case-sensitive.</summary>
    public string? Shortcode { get; set; }
}
