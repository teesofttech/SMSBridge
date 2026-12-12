using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.SignalWire;

internal sealed class SignalWireSmsProvider(string name, SignalWireOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.SignalWire;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!SignalWireSmsRequestMapper.ValidE164(message.To))
            return SmsSendResult.Failed(Name, "invalid_recipient", "SignalWire requires one recipient in E.164 format.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (!SignalWireSmsRequestMapper.ValidE164(sender))
            return SmsSendResult.Failed(Name, "invalid_sender", "SignalWire requires a From number in E.164 format.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "SignalWire requires message text.");

        using var request = SignalWireSmsRequestMapper.CreateRequest(message, options, sender);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.SignalWire, request, Name, "SignalWire",
            (body, status) => SignalWireSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
