using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.MultiTexter;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the MultiTexter v2 SMS API.</summary>
public static class MultiTexterProviderBuilder
{
    public static SmsBridgeBuilder UseMultiTexter(this SmsBridgeBuilder builder, string name,
        Action<MultiTexterProviderConfig> configure)
    {
        var config = new MultiTexterProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.Email) || !config.Email.Contains('@') || string.IsNullOrWhiteSpace(config.Password))
            throw new SmsBridgeException($"MultiTexter provider '{name}' requires the account Email and Password.");
        if (!MultiTexterSmsRequestMapper.ValidSender(config.SenderName))
            throw new SmsBridgeException($"MultiTexter provider '{name}' requires a SenderName of at most 11 characters.");

        var options = new MultiTexterOptions
        {
            Email = config.Email.Trim(), Password = config.Password,
            SenderName = config.SenderName!, ForceDndDelivery = config.ForceDndDelivery
        };
        // Credentials travel in the JSON body: never follow redirects that could repost them.
        builder.Services.AddHttpClient(HttpClientNames.MultiTexter).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new MultiTexterSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class MultiTexterProviderConfig
{
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? SenderName { get; set; }
    public bool ForceDndDelivery { get; set; }
}
