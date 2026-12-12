using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.FortySixElks;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for the 46elks SMS API.</summary>
public static class FortySixElksProviderBuilder
{
    public static SmsBridgeBuilder UseFortySixElks(this SmsBridgeBuilder builder, string name,
        Action<FortySixElksProviderConfig> configure)
    {
        var config = new FortySixElksProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.ApiUsername) || string.IsNullOrWhiteSpace(config.ApiPassword) ||
            config.ApiUsername.Contains(':') || config.ApiUsername.Any(char.IsControl) || config.ApiPassword.Any(char.IsControl) ||
            config.ApiUsername != config.ApiUsername.Trim() || config.ApiPassword != config.ApiPassword.Trim())
            throw new SmsBridgeException(
                $"46elks provider '{name}' requires ApiUsername (without ':') and ApiPassword, without surrounding whitespace.");
        if (!FortySixElksSmsRequestMapper.ValidSender(config.From))
            throw new SmsBridgeException(
                $"46elks provider '{name}' requires From to be an alphanumeric sender of at most 11 characters starting with a letter, or an E.164 number.");
        string? callbackUrl = null;
        if (!string.IsNullOrWhiteSpace(config.CallbackUrl))
        {
            var trimmed = config.CallbackUrl.Trim();
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var callback) ||
                (callback.Scheme != Uri.UriSchemeHttps && callback.Scheme != Uri.UriSchemeHttp) ||
                !string.IsNullOrEmpty(callback.Fragment))
                throw new SmsBridgeException($"46elks provider '{name}' requires CallbackUrl to be an absolute HTTP(S) URL without a fragment.");
            // Send exactly what was validated: Uri.TryCreate ignores surrounding whitespace.
            callbackUrl = trimmed;
        }

        var options = new FortySixElksOptions
        {
            ApiUsername = config.ApiUsername, ApiPassword = config.ApiPassword,
            From = config.From!, CallbackUrl = callbackUrl
        };
        // The Authorization header carries credentials; redirects must not repost them elsewhere.
        builder.Services.AddHttpClient(HttpClientNames.FortySixElks).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new FortySixElksSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class FortySixElksProviderConfig
{
    public string? ApiUsername { get; set; }
    public string? ApiPassword { get; set; }
    public string? From { get; set; }
    /// <summary>Optional delivery-report webhook sent as <c>whendelivered</c>.</summary>
    public string? CallbackUrl { get; set; }
}
