using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.SmsLeopard;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the SMSLeopard SMS API.</summary>
public static class SmsLeopardProviderBuilder
{
    public static SmsBridgeBuilder UseSmsLeopard(this SmsBridgeBuilder builder, string name, Action<SmsLeopardProviderConfig> configure)
    {
        var config = new SmsLeopardProviderConfig();
        configure(config);
        if (!SmsLeopardSmsRequestMapper.ValidCredential(config.ApiKey))
            throw new SmsBridgeException($"SMSLeopard provider '{name}' requires an ApiKey without whitespace or colons.");
        if (!SmsLeopardSmsRequestMapper.ValidCredential(config.ApiSecret))
            throw new SmsBridgeException($"SMSLeopard provider '{name}' requires an ApiSecret without whitespace or colons.");
        if (!SmsLeopardSmsRequestMapper.ValidSource(config.Source))
            throw new SmsBridgeException($"SMSLeopard provider '{name}' requires a Source sender ID without surrounding whitespace.");

        var options = new SmsLeopardOptions { ApiKey = config.ApiKey!, ApiSecret = config.ApiSecret!, Source = config.Source! };
        builder.Services.AddHttpClient(HttpClientNames.SmsLeopard).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new SmsLeopardSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class SmsLeopardProviderConfig
{
    public string? ApiKey { get; set; }
    public string? ApiSecret { get; set; }
    /// <summary>A sender ID assigned to the account; use SMS_Leopard for testing.</summary>
    public string? Source { get; set; }
}
