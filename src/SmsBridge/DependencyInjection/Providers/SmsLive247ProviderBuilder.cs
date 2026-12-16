using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.SmsLive247;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the SMSLive247 v5 API.</summary>
public static class SmsLive247ProviderBuilder
{
    public static SmsBridgeBuilder UseSmsLive247(this SmsBridgeBuilder builder, string name, Action<SmsLive247ProviderConfig> configure)
    {
        var config = new SmsLive247ProviderConfig();
        configure(config);
        if (!SmsLive247SmsRequestMapper.ValidApiKey(config.ApiKey))
            throw new SmsBridgeException($"SMSLive247 provider '{name}' requires an ApiKey without the Bearer prefix or whitespace.");
        if (!SmsLive247SmsRequestMapper.ValidSender(config.SenderId))
            throw new SmsBridgeException($"SMSLive247 provider '{name}' requires a SenderId without surrounding whitespace.");

        var options = new SmsLive247Options { ApiKey = config.ApiKey!, SenderId = config.SenderId! };
        builder.Services.AddHttpClient(HttpClientNames.SmsLive247).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new SmsLive247SmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class SmsLive247ProviderConfig
{
    public string? ApiKey { get; set; }
    public string? SenderId { get; set; }
}
