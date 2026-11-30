using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.NextSms;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for NextSMS outbound SMS.</summary>
public static class NextSmsProviderBuilder
{
    public static SmsBridgeBuilder UseNextSms(this SmsBridgeBuilder builder, string name,
        Action<NextSmsProviderConfig> configure)
    {
        var config = new NextSmsProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiToken) || config.ApiToken.Any(char.IsWhiteSpace))
            throw new SmsBridgeException($"NextSMS provider '{name}' requires ApiToken without the Bearer prefix.");
        if (string.IsNullOrWhiteSpace(config.From))
            throw new SmsBridgeException($"NextSMS provider '{name}' requires an approved sender ID.");

        var options = new NextSmsOptions
        {
            ApiToken = config.ApiToken,
            From = config.From
        };
        builder.Services.AddHttpClient(HttpClientNames.NextSms)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new NextSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class NextSmsProviderConfig
{
    public string? ApiToken { get; set; }
    public string? From { get; set; }
}
