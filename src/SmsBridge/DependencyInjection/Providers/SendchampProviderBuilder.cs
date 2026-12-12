using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Sendchamp;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the Sendchamp SMS API.</summary>
public static class SendchampProviderBuilder
{
    public static SmsBridgeBuilder UseSendchamp(this SmsBridgeBuilder builder, string name, Action<SendchampProviderConfig> configure)
    {
        var config = new SendchampProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.ApiKey) || !config.ApiKey.All(c => c is > ' ' and < '\u007f'))
            throw new SmsBridgeException($"Sendchamp provider '{name}' requires an ApiKey without the Bearer prefix or whitespace.");
        if (!SendchampSmsRequestMapper.ValidSender(config.Sender))
            throw new SmsBridgeException($"Sendchamp provider '{name}' requires an approved Sender without surrounding whitespace.");
        var route = config.Route?.Trim().ToLowerInvariant();
        if (route is null || !SendchampSmsRequestMapper.Routes.Contains(route))
            throw new SmsBridgeException($"Sendchamp provider '{name}' requires Route dnd, non_dnd or international.");

        var options = new SendchampOptions { ApiKey = config.ApiKey, Sender = config.Sender!, Route = route };
        builder.Services.AddHttpClient(HttpClientNames.Sendchamp).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new SendchampSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class SendchampProviderConfig
{
    public string? ApiKey { get; set; }
    public string? Sender { get; set; }
    public string? Route { get; set; } = "non_dnd";
}
