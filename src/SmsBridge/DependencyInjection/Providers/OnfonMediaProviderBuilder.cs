using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.OnfonMedia;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the Onfon Media SMS API.</summary>
public static class OnfonMediaProviderBuilder
{
    public static SmsBridgeBuilder UseOnfonMedia(this SmsBridgeBuilder builder, string name, Action<OnfonMediaProviderConfig> configure)
    {
        var config = new OnfonMediaProviderConfig();
        configure(config);
        if (!OnfonMediaSmsRequestMapper.ValidCredential(config.AccessKey))
            throw new SmsBridgeException($"Onfon Media provider '{name}' requires an AccessKey without whitespace.");
        if (!OnfonMediaSmsRequestMapper.ValidCredential(config.ApiKey))
            throw new SmsBridgeException($"Onfon Media provider '{name}' requires an ApiKey without whitespace.");
        if (!OnfonMediaSmsRequestMapper.ValidCredential(config.ClientId))
            throw new SmsBridgeException($"Onfon Media provider '{name}' requires a ClientId without whitespace.");
        if (!OnfonMediaSmsRequestMapper.ValidSenderId(config.SenderId))
            throw new SmsBridgeException($"Onfon Media provider '{name}' requires an approved SenderId without surrounding whitespace.");

        var options = new OnfonMediaOptions
        {
            AccessKey = config.AccessKey!, ApiKey = config.ApiKey!, ClientId = config.ClientId!, SenderId = config.SenderId!
        };
        builder.Services.AddHttpClient(HttpClientNames.OnfonMedia).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new OnfonMediaSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class OnfonMediaProviderConfig
{
    /// <summary>The access key Onfon issues for the AccessKey header.</summary>
    public string? AccessKey { get; set; }
    public string? ApiKey { get; set; }
    public string? ClientId { get; set; }
    public string? SenderId { get; set; }
}
