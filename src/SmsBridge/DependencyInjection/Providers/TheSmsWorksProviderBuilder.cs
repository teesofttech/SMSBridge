using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.TheSmsWorks;

namespace SmsBridge.DependencyInjection;

/// <summary>Registration extensions for The SMS Works REST API.</summary>
public static class TheSmsWorksProviderBuilder
{
    public static SmsBridgeBuilder UseTheSmsWorks(this SmsBridgeBuilder builder, string name,
        Action<TheSmsWorksProviderConfig> configure)
    {
        var config = new TheSmsWorksProviderConfig();
        configure(config);
        if (string.IsNullOrWhiteSpace(config.JwtToken) || config.JwtToken != config.JwtToken.Trim() ||
            !config.JwtToken.All(c => c is >= ' ' and < '\u007f'))
            throw new SmsBridgeException(
                $"The SMS Works provider '{name}' requires JwtToken exactly as generated, without surrounding whitespace.");
        if (!TheSmsWorksSmsRequestMapper.ValidSender(config.Sender))
            throw new SmsBridgeException(
                $"The SMS Works provider '{name}' requires a Sender of 3 to 11 letters or digits, or a numeric sender of up to 15 digits.");
        string? reportUrl = null;
        if (!string.IsNullOrWhiteSpace(config.DeliveryReportUrl))
        {
            var trimmed = config.DeliveryReportUrl.Trim();
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var url) ||
                (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp) || !string.IsNullOrEmpty(url.Fragment))
                throw new SmsBridgeException(
                    $"The SMS Works provider '{name}' requires DeliveryReportUrl to be an absolute HTTP(S) URL without a fragment.");
            reportUrl = trimmed;
        }

        var options = new TheSmsWorksOptions { JwtToken = config.JwtToken, Sender = config.Sender!, DeliveryReportUrl = reportUrl };
        builder.Services.AddHttpClient(HttpClientNames.TheSmsWorks).RedactLoggedHeaders(_ => true)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.AddProvider(name, sp => new TheSmsWorksSmsProvider(name, options, sp.GetRequiredService<IHttpClientFactory>()));
        return builder;
    }
}

public sealed class TheSmsWorksProviderConfig
{
    public string? JwtToken { get; set; }
    public string? Sender { get; set; }
    public string? DeliveryReportUrl { get; set; }
}
