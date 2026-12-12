using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.BulkSmsNigeria;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the BulkSMSNigeria API v2.</summary>
public static class BulkSmsNigeriaProviderBuilder
{
    public static SmsBridgeBuilder UseBulkSmsNigeria(this SmsBridgeBuilder builder, string name,
        Action<BulkSmsNigeriaProviderConfig> configure)
    {
        var config = new BulkSmsNigeriaProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.ApiToken) || !config.ApiToken.All(c => c is > ' ' and < '\u007f'))
            throw new SmsBridgeException($"BulkSMSNigeria provider '{name}' requires ApiToken without the Bearer prefix or whitespace.");
        if (!BulkSmsNigeriaSmsRequestMapper.ValidSender(config.From))
            throw new SmsBridgeException($"BulkSMSNigeria provider '{name}' requires a sender ID of at most 11 characters.");
        var gateway = string.IsNullOrWhiteSpace(config.Gateway) ? null : config.Gateway.Trim().ToLowerInvariant();
        if (gateway is not null && !BulkSmsNigeriaSmsRequestMapper.Gateways.Contains(gateway))
            throw new SmsBridgeException(
                $"BulkSMSNigeria provider '{name}' requires Gateway to be direct-refund, international, corporate, direct-corporate or otp.");
        string? callbackUrl = null;
        if (!string.IsNullOrWhiteSpace(config.CallbackUrl))
        {
            var trimmed = config.CallbackUrl.Trim();
            // BulkSMSNigeria webhooks are unsigned and require HTTPS.
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var callback) || callback.Scheme != Uri.UriSchemeHttps ||
                !string.IsNullOrEmpty(callback.Fragment))
                throw new SmsBridgeException($"BulkSMSNigeria provider '{name}' requires CallbackUrl to be an absolute HTTPS URL without a fragment.");
            callbackUrl = trimmed;
        }

        var options = new BulkSmsNigeriaOptions
        {
            ApiToken = config.ApiToken, From = config.From!, Gateway = gateway,
            CallbackUrl = callbackUrl, UseSandbox = config.UseSandbox
        };
        builder.Services.AddHttpClient(HttpClientNames.BulkSmsNigeria).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new BulkSmsNigeriaSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class BulkSmsNigeriaProviderConfig
{
    public string? ApiToken { get; set; }
    public string? From { get; set; }
    public string? Gateway { get; set; }
    public string? CallbackUrl { get; set; }
    public bool UseSandbox { get; set; }
}
