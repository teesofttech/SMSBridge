using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Telerivet;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for Telerivet REST API outbound SMS.</summary>
public static class TelerivetProviderBuilder
{
    /// <summary>Registers the Telerivet provider.</summary>
    public static SmsBridgeBuilder UseTelerivet(this SmsBridgeBuilder builder, string name,
        Action<TelerivetProviderConfig> configure)
    {
        var config = new TelerivetProviderConfig();
        configure(config);

        if (string.IsNullOrWhiteSpace(config.ApiKey))
            throw new SmsBridgeException($"Telerivet provider '{name}' requires an API key.");
        if (string.IsNullOrWhiteSpace(config.ProjectId))
            throw new SmsBridgeException($"Telerivet provider '{name}' requires a project ID.");
        // The key is the Basic username, so a colon would split it into a different credential.
        if (!config.ApiKey.All(c => c is > ' ' and < '\u007f' and not ':'))
            throw new SmsBridgeException($"Telerivet provider '{name}' API key contains invalid characters.");
        // The project ID is a URL path segment; keep it to the documented alphanumeric ID shape.
        if (!IsId(config.ProjectId))
            throw new SmsBridgeException($"Telerivet provider '{name}' project ID must contain only letters and digits.");
        if (config.RouteId is not null && !IsId(config.RouteId))
            throw new SmsBridgeException($"Telerivet provider '{name}' route ID must contain only letters and digits.");

        var options = new TelerivetOptions
        {
            ApiKey = config.ApiKey,
            ProjectId = config.ProjectId,
            RouteId = config.RouteId
        };
        // Disable redirects so the Basic credential is never replayed to another host.
        builder.Services.AddHttpClient(HttpClientNames.Telerivet).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, services => new TelerivetSmsProvider(
            name, options, services.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }

    private static bool IsId(string value) =>
        value.Length is > 0 and <= 34 && value.All(char.IsAsciiLetterOrDigit);
}

/// <summary>Mutable configuration object used when calling <c>.UseTelerivet()</c>.</summary>
public sealed class TelerivetProviderConfig
{
    public string? ApiKey { get; set; }
    public string? ProjectId { get; set; }
    public string? RouteId { get; set; }
}
