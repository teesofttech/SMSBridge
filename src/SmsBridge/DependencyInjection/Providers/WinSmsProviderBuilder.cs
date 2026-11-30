using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.WinSms;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for WinSMS outbound SMS.</summary>
public static class WinSmsProviderBuilder
{
    public static SmsBridgeBuilder UseWinSms(this SmsBridgeBuilder builder, string name,
        Action<WinSmsProviderConfig> configure)
    {
        var config = new WinSmsProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey) || config.ApiKey.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
            throw new SmsBridgeException($"WinSMS provider '{name}' requires an API key.");
        if (config.MaxSegments is < 1 or > 6)
            throw new SmsBridgeException($"WinSMS provider '{name}' requires MaxSegments between 1 and 6.");

        var options = new WinSmsOptions
        {
            ApiKey = config.ApiKey,
            MaxSegments = config.MaxSegments
        };
        builder.Services.AddHttpClient(HttpClientNames.WinSms)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new WinSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class WinSmsProviderConfig
{
    public string? ApiKey { get; set; }
    public int MaxSegments { get; set; } = 1;
}
