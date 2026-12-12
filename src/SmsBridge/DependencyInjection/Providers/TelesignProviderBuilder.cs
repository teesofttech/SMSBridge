using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Telesign;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the Telesign SMS API.</summary>
public static class TelesignProviderBuilder
{
    public static SmsBridgeBuilder UseTelesign(this SmsBridgeBuilder builder, string name, Action<TelesignProviderConfig> configure)
    {
        var config = new TelesignProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.CustomerId) || config.CustomerId.Contains(':') ||
            !config.CustomerId.All(c => c is > ' ' and < '\u007f'))
            throw new SmsBridgeException($"Telesign provider '{name}' requires a CustomerId without ':' or whitespace.");
        if (string.IsNullOrWhiteSpace(config.ApiKey) || !config.ApiKey.All(c => c is > ' ' and < '\u007f'))
            throw new SmsBridgeException($"Telesign provider '{name}' requires an ApiKey without whitespace.");
        var messageType = config.MessageType?.Trim().ToUpperInvariant();
        if (messageType is null || !TelesignSmsRequestMapper.MessageTypes.Contains(messageType))
            throw new SmsBridgeException($"Telesign provider '{name}' requires MessageType ARN, OTP or MKT.");

        var options = new TelesignOptions { CustomerId = config.CustomerId, ApiKey = config.ApiKey, MessageType = messageType };
        builder.Services.AddHttpClient(HttpClientNames.Telesign).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new TelesignSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class TelesignProviderConfig
{
    public string? CustomerId { get; set; }
    public string? ApiKey { get; set; }
    public string? MessageType { get; set; } = "ARN";
}
