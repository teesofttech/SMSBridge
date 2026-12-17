using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Bandwidth;

internal sealed class BandwidthSmsProvider(string name, BandwidthOptions options, IHttpClientFactory factory,
    TimeProvider? timeProvider = null) : ISmsProvider, IDisposable
{
    private static readonly ClientCredentialsEndpoint OAuth = new(
        "Bandwidth", HttpClientNames.BandwidthOAuth, "https://api.bandwidth.com/api/v1/oauth2/token");
    private readonly ClientCredentialsTokenProvider _tokens = new(name, OAuth, options.ClientId, options.ClientSecret,
        factory, timeProvider ?? TimeProvider.System);
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Bandwidth;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (!BandwidthSmsRequestMapper.IsE164(sender))
            return SmsSendResult.Failed(Name, "invalid_sender", "Bandwidth requires an E.164 sender number.");
        if (!BandwidthSmsRequestMapper.IsE164(message.To))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Bandwidth requires an E.164 recipient number.");
        if (string.IsNullOrWhiteSpace(message.Body) || message.Body.EnumerateRunes().Count() > 2048)
            return SmsSendResult.Failed(Name, "invalid_message", "Bandwidth SMS text must contain 1 to 2048 characters.");

        var authentication = await _tokens.GetAsync(cancellationToken);
        if (authentication.Failure is not null)
            return authentication.Failure;

        using var request = BandwidthSmsRequestMapper.CreateRequest(message, options, sender, authentication.Token!);
        var result = await JsonSmsSender.SendAsync(factory, HttpClientNames.Bandwidth, request, Name, "Bandwidth",
            (body, status) => BandwidthSmsResponseMapper.Map(Name, body, status), cancellationToken);
        if (result.ErrorCode == "401")
            _tokens.Invalidate(authentication.Token!);
        // Never replay a message submission automatically, even when authentication fails.
        return result;
    }

    public void Dispose() => _tokens.Dispose();
}
