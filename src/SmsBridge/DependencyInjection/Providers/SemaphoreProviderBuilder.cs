using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Semaphore;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Semaphore outbound SMS.</summary>
public static class SemaphoreProviderBuilder
{
    public static SmsBridgeBuilder UseSemaphore(this SmsBridgeBuilder builder, string name,
        Action<SemaphoreProviderConfig> configure)
    {
        var config = new SemaphoreProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey))
            throw new SmsBridgeException($"Semaphore provider '{name}' requires an API key.");
        if (config.SenderName is not null && string.IsNullOrWhiteSpace(config.SenderName))
            throw new SmsBridgeException($"Semaphore provider '{name}' requires a non-blank sender name when one is set.");

        var options = new SemaphoreOptions
        {
            ApiKey = config.ApiKey,
            SenderName = config.SenderName
        };
        // The API key travels in the form body, so a followed redirect would repost it elsewhere.
        builder.Services.AddHttpClient(HttpClientNames.Semaphore).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new SemaphoreSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class SemaphoreProviderConfig
{
    public string? ApiKey { get; set; }
    public string? SenderName { get; set; }
}
