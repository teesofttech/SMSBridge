using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.ClickSend;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for ClickSend REST v3 SMS.</summary>
public static class ClickSendProviderBuilder
{
    public static SmsBridgeBuilder UseClickSend(this SmsBridgeBuilder builder, string name,
        Action<ClickSendProviderConfig> configure)
    {
        var config = new ClickSendProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.Username) || config.Username.Contains(':') || config.Username.Any(char.IsControl))
            throw new SmsBridgeException($"ClickSend provider '{name}' requires a valid Basic authentication username.");
        if (string.IsNullOrWhiteSpace(config.ApiKey) || config.ApiKey.Any(char.IsControl))
            throw new SmsBridgeException($"ClickSend provider '{name}' requires an API key.");
        if (string.IsNullOrWhiteSpace(config.From) || config.From.Any(char.IsControl))
            throw new SmsBridgeException($"ClickSend provider '{name}' requires a sender.");
        var options = new ClickSendOptions { Username = config.Username, ApiKey = config.ApiKey, From = config.From };
        builder.Services.AddHttpClient(HttpClientNames.ClickSend).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new ClickSendSmsProvider(name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class ClickSendProviderConfig
{
    public string? Username { get; set; }
    public string? ApiKey { get; set; }
    public string? From { get; set; }
}
