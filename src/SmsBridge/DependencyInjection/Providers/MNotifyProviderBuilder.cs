using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.MNotify;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for mNotify BMS v2 quick SMS.</summary>
public static class MNotifyProviderBuilder
{
    public static SmsBridgeBuilder UseMNotify(this SmsBridgeBuilder builder, string name,
        Action<MNotifyProviderConfig> configure)
    {
        var config = new MNotifyProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey))
            throw new SmsBridgeException($"mNotify provider '{name}' requires an enabled API key.");
        if (string.IsNullOrWhiteSpace(config.Sender) || config.Sender.Length > 11)
            throw new SmsBridgeException($"mNotify provider '{name}' requires an approved sender of at most 11 characters.");

        var options = new MNotifyOptions { ApiKey = config.ApiKey, Sender = config.Sender };
        // The official API requires the key in the URL. Do not log request URLs.
        builder.Services.AddHttpClient(HttpClientNames.MNotify)
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new MNotifySmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class MNotifyProviderConfig
{
    public string? ApiKey { get; set; }
    public string? Sender { get; set; }
}
