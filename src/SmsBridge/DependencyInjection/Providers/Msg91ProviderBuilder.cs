using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Msg91;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for MSG91 template SMS.</summary>
public static class Msg91ProviderBuilder
{
    public static SmsBridgeBuilder UseMsg91(this SmsBridgeBuilder builder, string name,
        Action<Msg91ProviderConfig> configure)
    {
        var config = new Msg91ProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.AuthKey) || config.AuthKey.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
            throw new SmsBridgeException($"MSG91 provider '{name}' requires a valid authentication key.");
        if (string.IsNullOrWhiteSpace(config.TemplateId) || config.TemplateId.Any(char.IsControl))
            throw new SmsBridgeException($"MSG91 provider '{name}' requires an SMS template ID.");
        if (!Msg91SmsRequestMapper.IsVariableName(config.BodyVariable))
            throw new SmsBridgeException($"MSG91 provider '{name}' requires a valid body variable distinct from mobiles.");
        var options = new Msg91Options
        {
            AuthKey = config.AuthKey, TemplateId = config.TemplateId, BodyVariable = config.BodyVariable!
        };
        builder.Services.AddHttpClient(HttpClientNames.Msg91)
            .RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new Msg91SmsProvider(name, options,
            services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class Msg91ProviderConfig
{
    public string? AuthKey { get; set; }
    public string? TemplateId { get; set; }
    public string? BodyVariable { get; set; }
}
