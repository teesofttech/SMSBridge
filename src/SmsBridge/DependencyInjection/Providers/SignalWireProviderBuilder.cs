using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.SignalWire;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the SignalWire Compatibility (LaML) messaging API.</summary>
public static class SignalWireProviderBuilder
{
    public static SmsBridgeBuilder UseSignalWire(this SmsBridgeBuilder builder, string name, Action<SignalWireProviderConfig> configure)
    {
        var config = new SignalWireProviderConfig();
        configure(config);
        if (!SignalWireSmsRequestMapper.ValidSpaceName(config.SpaceName))
            throw new SmsBridgeException(
                $"SignalWire provider '{name}' requires SpaceName to be the Space subdomain only (\"acme\" for acme.signalwire.com).");
        if (!SignalWireSmsRequestMapper.ValidProjectId(config.ProjectId))
            throw new SmsBridgeException($"SignalWire provider '{name}' requires a ProjectId of letters, digits and hyphens.");
        if (string.IsNullOrWhiteSpace(config.ApiToken) || !config.ApiToken.All(c => c is > ' ' and < '\u007f'))
            throw new SmsBridgeException($"SignalWire provider '{name}' requires an ApiToken without whitespace.");
        if (!SignalWireSmsRequestMapper.ValidE164(config.From))
            throw new SmsBridgeException($"SignalWire provider '{name}' requires From to be an E.164 number such as +15551234567.");
        string? callback = null;
        if (!string.IsNullOrWhiteSpace(config.StatusCallbackUrl))
        {
            var trimmed = config.StatusCallbackUrl.Trim();
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var url) ||
                (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp) || !string.IsNullOrEmpty(url.Fragment))
                throw new SmsBridgeException($"SignalWire provider '{name}' requires StatusCallbackUrl to be an absolute HTTP(S) URL without a fragment.");
            callback = trimmed;
        }

        var options = new SignalWireOptions
        {
            SpaceName = config.SpaceName!.ToLowerInvariant(), ProjectId = config.ProjectId!,
            ApiToken = config.ApiToken, From = config.From!, StatusCallbackUrl = callback
        };
        builder.Services.AddHttpClient(HttpClientNames.SignalWire).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new SignalWireSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class SignalWireProviderConfig
{
    public string? SpaceName { get; set; }
    public string? ProjectId { get; set; }
    public string? ApiToken { get; set; }
    public string? From { get; set; }
    public string? StatusCallbackUrl { get; set; }
}
