using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.GatewayApi;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for GatewayAPI Mobile Messaging (SMS/RCS).</summary>
public static class GatewayApiProviderBuilder
{
    public static SmsBridgeBuilder UseGatewayApi(this SmsBridgeBuilder builder, string name,
        Action<GatewayApiProviderConfig> configure)
    {
        var config = new GatewayApiProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.ApiToken) || !config.ApiToken.All(c => c is > ' ' and < '\u007f'))
            throw new SmsBridgeException($"GatewayAPI provider '{name}' requires ApiToken without the Token prefix or whitespace.");
        if (config.From is null || !GatewayApiSmsRequestMapper.ValidSender(config.From))
            throw new SmsBridgeException($"GatewayAPI provider '{name}' requires a sender of 3 to 18 characters.");
        var baseUrl = config.BaseUrl?.TrimEnd('/');
        if (!string.Equals(baseUrl, "https://messaging.gatewayapi.com", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(baseUrl, "https://messaging.gatewayapi.eu", StringComparison.OrdinalIgnoreCase))
            throw new SmsBridgeException($"GatewayAPI provider '{name}' requires a supported HTTPS Messaging API BaseUrl (.com or .eu).");
        var options = new GatewayApiOptions { ApiToken = config.ApiToken, From = config.From, BaseUrl = baseUrl! };
        builder.Services.AddHttpClient(HttpClientNames.GatewayApi).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new GatewayApiSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class GatewayApiProviderConfig
{
    public string? ApiToken { get; set; }
    public string? From { get; set; }
    public string BaseUrl { get; set; } = "https://messaging.gatewayapi.com";
}
