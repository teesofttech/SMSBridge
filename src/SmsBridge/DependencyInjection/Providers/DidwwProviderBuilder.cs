using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Didww;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for DIDWW outbound SMS.</summary>
public static class DidwwProviderBuilder
{
    public static SmsBridgeBuilder UseDidww(this SmsBridgeBuilder builder, string name,
        Action<DidwwProviderConfig> configure)
    {
        var config = new DidwwProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.Username) || config.Username.Contains(':'))
            throw new SmsBridgeException($"DIDWW provider '{name}' requires a username without a colon.");
        if (string.IsNullOrWhiteSpace(config.Password))
            throw new SmsBridgeException($"DIDWW provider '{name}' requires a password.");
        if (string.IsNullOrWhiteSpace(config.From))
            throw new SmsBridgeException($"DIDWW provider '{name}' requires a sender number.");

        var options = new DidwwOptions
        {
            Username = config.Username,
            Password = config.Password,
            From = config.From
        };
        builder.Services.AddHttpClient(HttpClientNames.Didww).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new DidwwSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class DidwwProviderConfig
{
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? From { get; set; }
}
