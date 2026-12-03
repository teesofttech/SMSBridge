using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.ClickSend;

internal sealed class ClickSendSmsProvider(string name, ClickSendOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.ClickSend;
    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (!ClickSendSmsRequestMapper.IsE164(message.To))
            return SmsSendResult.Failed(Name, "invalid_recipient", "ClickSend requires an E.164 recipient.");
        if (string.IsNullOrWhiteSpace(sender) || sender.Any(char.IsControl))
            return SmsSendResult.Failed(Name, "invalid_sender", "ClickSend requires a valid sender.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "ClickSend requires non-empty SMS text.");
        using var request = ClickSendSmsRequestMapper.CreateRequest(message, options, sender);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.ClickSend, request, Name, "ClickSend",
            (body, status) => ClickSendSmsResponseMapper.Map(Name, body, status, message.To), cancellationToken);
    }
}
