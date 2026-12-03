using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.BulkSms;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for BulkSMS.com JSON outbound SMS.</summary>
public static class BulkSmsProviderBuilder
{
    public static SmsBridgeBuilder UseBulkSms(this SmsBridgeBuilder builder, string name,
        Action<BulkSmsProviderConfig> configure)
    {
        var config = new BulkSmsProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.TokenId) || config.TokenId.Contains(':') || config.TokenId.Any(char.IsControl))
            throw new SmsBridgeException($"BulkSMS provider '{name}' requires a valid token ID.");
        if (string.IsNullOrWhiteSpace(config.TokenSecret) || config.TokenSecret.Any(char.IsControl))
            throw new SmsBridgeException($"BulkSMS provider '{name}' requires a valid token secret.");
        if (config.From?.Any(char.IsControl) == true)
            throw new SmsBridgeException($"BulkSMS provider '{name}' requires a valid sender.");
        var options = new BulkSmsOptions { TokenId = config.TokenId, TokenSecret = config.TokenSecret, From = config.From };
        builder.Services.AddHttpClient(HttpClientNames.BulkSms).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new BulkSmsSmsProvider(name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class BulkSmsProviderConfig
{
    public string? TokenId { get; set; }
    public string? TokenSecret { get; set; }
    public string? From { get; set; }
}
