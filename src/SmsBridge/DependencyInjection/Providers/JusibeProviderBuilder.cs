using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Jusibe;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Jusibe outbound SMS.</summary>
public static class JusibeProviderBuilder
{
    public static SmsBridgeBuilder UseJusibe(this SmsBridgeBuilder builder, string name,
        Action<JusibeProviderConfig> configure)
    {
        var config = new JusibeProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.PublicKey) || config.PublicKey.Contains(':'))
            throw new SmsBridgeException($"Jusibe provider '{name}' requires a public key without a colon.");
        if (string.IsNullOrWhiteSpace(config.AccessToken))
            throw new SmsBridgeException($"Jusibe provider '{name}' requires an access token.");
        if (string.IsNullOrWhiteSpace(config.From))
            throw new SmsBridgeException($"Jusibe provider '{name}' requires a sender ID.");

        var options = new JusibeOptions
        {
            PublicKey = config.PublicKey,
            AccessToken = config.AccessToken,
            From = config.From
        };
        builder.Services.AddHttpClient(HttpClientNames.Jusibe)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new JusibeSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class JusibeProviderConfig
{
    public string? PublicKey { get; set; }
    public string? AccessToken { get; set; }
    public string? From { get; set; }
}
