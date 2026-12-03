using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Bandwidth;

internal sealed class BandwidthSmsProvider(string name, BandwidthOptions options, IHttpClientFactory factory) : ISmsProvider
{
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

        using var request = BandwidthSmsRequestMapper.CreateRequest(message, options, sender);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Bandwidth, request, Name, "Bandwidth",
            (body, status) => BandwidthSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
