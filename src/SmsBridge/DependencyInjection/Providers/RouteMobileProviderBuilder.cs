using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.RouteMobile;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Route Mobile SGN JSON SMS.</summary>
public static class RouteMobileProviderBuilder
{
    public static SmsBridgeBuilder UseRouteMobile(this SmsBridgeBuilder builder, string name, Action<RouteMobileProviderConfig> configure)
    {
        var config = new RouteMobileProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.Username) || config.Username.Any(char.IsControl))
            throw new SmsBridgeException($"Route Mobile provider '{name}' requires a username.");
        if (string.IsNullOrWhiteSpace(config.Password) || config.Password.Any(char.IsControl))
            throw new SmsBridgeException($"Route Mobile provider '{name}' requires a password.");
        if (!RouteMobileSmsRequestMapper.ValidSender(config.From))
            throw new SmsBridgeException($"Route Mobile provider '{name}' requires a valid sender.");
        var options = new RouteMobileOptions { Username = config.Username, Password = config.Password, From = config.From! };
        builder.Services.AddHttpClient(HttpClientNames.RouteMobile).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new RouteMobileSmsProvider(name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class RouteMobileProviderConfig
{
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? From { get; set; }
}
