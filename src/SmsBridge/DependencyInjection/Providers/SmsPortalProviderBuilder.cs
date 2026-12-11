using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.SmsPortal;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for SmsPortal REST v3 outbound SMS.</summary>
public static class SmsPortalProviderBuilder
{
    /// <summary>Registers the SmsPortal REST v3 provider.</summary>
    public static SmsBridgeBuilder UseSmsPortal(this SmsBridgeBuilder builder, string name,
        Action<SmsPortalProviderConfig> configure)
    {
        var config = new SmsPortalProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ClientId))
            throw new SmsBridgeException($"SMSPortal provider '{name}' requires a client ID.");
        if (string.IsNullOrWhiteSpace(config.ApiSecret))
            throw new SmsBridgeException($"SMSPortal provider '{name}' requires an API secret.");
        if (string.IsNullOrWhiteSpace(config.From))
            throw new SmsBridgeException($"SMSPortal provider '{name}' requires a sender ID.");

        if (config.ClientId.Contains(':'))
            throw new SmsBridgeException($"SMSPortal provider '{name}' client ID must not contain a colon.");
        if (config.From.Length > 11)
            throw new SmsBridgeException($"SMSPortal provider '{name}' sender ID must not exceed 11 characters.");

        var options = new SmsPortalOptions
        {
            ClientId = config.ClientId,
            ApiSecret = config.ApiSecret,
            From = config.From
        };
        // Disable redirects to keep authentication and submission on the configured host.
        builder.Services.AddHttpClient(HttpClientNames.SmsPortal).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new SmsPortalSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

/// <summary>Mutable configuration object used when calling <c>.UseSmsPortal()</c>.</summary>
public sealed class SmsPortalProviderConfig
{
    public string? ClientId { get; set; }
    public string? ApiSecret { get; set; }
    public string? From { get; set; }
}
