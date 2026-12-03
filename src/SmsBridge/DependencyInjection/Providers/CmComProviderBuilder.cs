using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.CmCom;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for CM.com Business Messaging outbound SMS.</summary>
public static class CmComProviderBuilder
{
    public static SmsBridgeBuilder UseCmCom(this SmsBridgeBuilder builder, string name, Action<CmComProviderConfig> configure)
    {
        var config = new CmComProviderConfig(); configure(config);
        if (!Guid.TryParseExact(config.ProductToken, "D", out var token) || token == Guid.Empty)
            throw new SmsBridgeException($"CM.com provider '{name}' requires a hyphenated product token.");
        if (string.IsNullOrWhiteSpace(config.From) || config.From.Any(char.IsControl))
            throw new SmsBridgeException($"CM.com provider '{name}' requires a sender.");
        var options = new CmComOptions { ProductToken = config.ProductToken!, From = config.From };
        builder.Services.AddHttpClient(HttpClientNames.CmCom).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new CmComSmsProvider(name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class CmComProviderConfig
{
    public string? ProductToken { get; set; }
    public string? From { get; set; }
}
