using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.FireText;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the FireText sendsms API.</summary>
public static class FireTextProviderBuilder
{
    public static SmsBridgeBuilder UseFireText(this SmsBridgeBuilder builder, string name, Action<FireTextProviderConfig> configure)
    {
        var config = new FireTextProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.ApiKey) || !config.ApiKey.All(c => c is > ' ' and < '\u007f'))
            throw new SmsBridgeException($"FireText provider '{name}' requires an ApiKey without whitespace.");
        if (!FireTextSmsRequestMapper.ValidSender(config.From))
            throw new SmsBridgeException($"FireText provider '{name}' requires From to be 3 to 11 letters or digits.");

        var options = new FireTextOptions { ApiKey = config.ApiKey, From = config.From! };
        // The API key travels in the form body; never follow a redirect that could repost it.
        builder.Services.AddHttpClient(HttpClientNames.FireText).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new FireTextSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class FireTextProviderConfig
{
    public string? ApiKey { get; set; }
    public string? From { get; set; }
}
