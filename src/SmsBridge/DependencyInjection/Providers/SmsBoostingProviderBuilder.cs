using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.SmsBoosting;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the SMSBoosting A2P SMS Boosting v1 API.</summary>
public static class SmsBoostingProviderBuilder
{
    public static SmsBridgeBuilder UseSmsBoosting(this SmsBridgeBuilder builder, string name,
        Action<SmsBoostingProviderConfig> configure)
    {
        var config = new SmsBoostingProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey))
            throw new SmsBridgeException($"SMSBoosting provider '{name}' requires an API key.");
        if (!config.ApiKey.All(c => c is > ' ' and < '\u007f'))
            throw new SmsBridgeException($"SMSBoosting provider '{name}' API key contains invalid characters.");
        if (string.IsNullOrWhiteSpace(config.From))
            throw new SmsBridgeException($"SMSBoosting provider '{name}' requires a sender ID.");
        var baseUrl = string.IsNullOrWhiteSpace(config.BaseUrl)
            ? SmsBoostingSmsRequestMapper.DefaultBaseUrl : config.BaseUrl.TrimEnd('/');
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
            throw new SmsBridgeException($"SMSBoosting provider '{name}' requires an HTTPS base URL.");

        var options = new SmsBoostingOptions
        {
            ApiKey = config.ApiKey,
            From = config.From,
            SmsType = config.SmsType,
            BaseUrl = baseUrl
        };
        // Disable redirects so the Bearer key is never replayed to another host.
        builder.Services.AddHttpClient(HttpClientNames.SmsBoosting).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new SmsBoostingSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

/// <summary>Mutable configuration object used when calling <c>.UseSmsBoosting()</c>.</summary>
public sealed class SmsBoostingProviderConfig
{
    public string? ApiKey { get; set; }
    public string? From { get; set; }
    public string? SmsType { get; set; }
    public string? BaseUrl { get; set; }
}
