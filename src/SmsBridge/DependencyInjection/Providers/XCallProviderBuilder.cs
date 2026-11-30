using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.XCall;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for XCall outbound SMS.</summary>
public static class XCallProviderBuilder
{
    public static SmsBridgeBuilder UseXCall(this SmsBridgeBuilder builder, string name,
        Action<XCallProviderConfig> configure)
    {
        var config = new XCallProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.AuthToken) || config.AuthToken.Any(char.IsWhiteSpace))
            throw new SmsBridgeException($"XCall provider '{name}' requires an AuthToken without the Basic prefix.");
        if (string.IsNullOrWhiteSpace(config.From))
            throw new SmsBridgeException($"XCall provider '{name}' requires a sender.");

        var options = new XCallOptions { AuthToken = config.AuthToken, From = config.From };
        builder.Services.AddHttpClient(HttpClientNames.XCall)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new XCallSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class XCallProviderConfig
{
    public string? AuthToken { get; set; }
    public string? From { get; set; }
}
