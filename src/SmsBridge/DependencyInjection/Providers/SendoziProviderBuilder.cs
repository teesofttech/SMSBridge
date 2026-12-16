using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Sendozi;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the Sendozi SMS API.</summary>
public static class SendoziProviderBuilder
{
    public static SmsBridgeBuilder UseSendozi(this SmsBridgeBuilder builder, string name, Action<SendoziProviderConfig> configure)
    {
        var config = new SendoziProviderConfig();
        configure(config);
        if (!SendoziSmsRequestMapper.ValidApiKey(config.ApiKey))
            throw new SmsBridgeException($"Sendozi provider '{name}' requires an ApiKey without the Bearer prefix or whitespace.");
        if (!SendoziSmsRequestMapper.ValidSender(config.Sender))
            throw new SmsBridgeException($"Sendozi provider '{name}' requires an approved Sender of at most 11 characters without surrounding whitespace.");
        var route = config.Route?.Trim().ToLowerInvariant();
        if (route is null || !SendoziSmsRequestMapper.Routes.Contains(route))
            throw new SmsBridgeException($"Sendozi provider '{name}' requires Route transactional or promotional.");

        var options = new SendoziOptions { ApiKey = config.ApiKey!, Sender = config.Sender!, Route = route };
        builder.Services.AddHttpClient(HttpClientNames.Sendozi).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new SendoziSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class SendoziProviderConfig
{
    public string? ApiKey { get; set; }
    public string? Sender { get; set; }
    /// <summary>Required: transactional or promotional. Sendozi has no default route.</summary>
    public string? Route { get; set; }
}
