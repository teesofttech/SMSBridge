using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Eudor;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the Eudor Bulk SMS API v1.</summary>
public static class EudorProviderBuilder
{
    public static SmsBridgeBuilder UseEudor(this SmsBridgeBuilder builder, string name, Action<EudorProviderConfig> configure)
    {
        var config = new EudorProviderConfig();
        configure(config);
        if (!EudorSmsRequestMapper.TryNormaliseBaseUrl(config.BaseUrl, out var baseUrl))
            throw new SmsBridgeException($"Eudor provider '{name}' requires the provisioned BaseUrl as an absolute HTTPS URL without credentials, query or fragment.");
        if (!EudorSmsRequestMapper.ValidApiKey(config.ApiKey))
            throw new SmsBridgeException($"Eudor provider '{name}' requires an ApiKey without the Bearer prefix or whitespace.");
        if (!EudorSmsRequestMapper.ValidSender(config.SenderId))
            throw new SmsBridgeException($"Eudor provider '{name}' requires an approved SenderId without surrounding whitespace.");

        var options = new EudorOptions { BaseUrl = baseUrl, ApiKey = config.ApiKey!, SenderId = config.SenderId! };
        builder.Services.AddHttpClient(HttpClientNames.Eudor).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new EudorSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class EudorProviderConfig
{
    public string? BaseUrl { get; set; }
    public string? ApiKey { get; set; }
    public string? SenderId { get; set; }
}
