using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Sendexa;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Sendexa outbound SMS.</summary>
public static class SendexaProviderBuilder
{
    public static SmsBridgeBuilder UseSendexa(this SmsBridgeBuilder builder, string name,
        Action<SendexaProviderConfig> configure)
    {
        var config = new SendexaProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.AuthToken) || config.AuthToken.Any(char.IsWhiteSpace))
            throw new SmsBridgeException($"Sendexa provider '{name}' requires AuthToken without the Basic prefix.");
        if (string.IsNullOrWhiteSpace(config.From))
            throw new SmsBridgeException($"Sendexa provider '{name}' requires an approved sender ID.");

        var options = new SendexaOptions
        {
            AuthToken = config.AuthToken,
            From = config.From
        };
        builder.Services.AddHttpClient(HttpClientNames.Sendexa)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new SendexaProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class SendexaProviderConfig
{
    public string? AuthToken { get; set; }
    public string? From { get; set; }
}
