using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.KudiSms;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for KudiSMS corporate SMS.</summary>
public static class KudiSmsProviderBuilder
{
    public static SmsBridgeBuilder UseKudiSms(this SmsBridgeBuilder builder, string name,
        Action<KudiSmsProviderConfig> configure)
    {
        var config = new KudiSmsProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey))
            throw new SmsBridgeException($"KudiSMS provider '{name}' requires an API key.");
        if (string.IsNullOrWhiteSpace(config.From))
            throw new SmsBridgeException($"KudiSMS provider '{name}' requires an approved corporate sender ID.");

        var options = new KudiSmsOptions { ApiKey = config.ApiKey, From = config.From };
        builder.Services.AddHttpClient(HttpClientNames.KudiSms)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new KudiSmsSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class KudiSmsProviderConfig
{
    public string? ApiKey { get; set; }
    public string? From { get; set; }
}
