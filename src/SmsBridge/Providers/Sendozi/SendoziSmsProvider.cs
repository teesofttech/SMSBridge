using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Sendozi;

internal sealed class SendoziSmsProvider(string name, SendoziOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Sendozi;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!SendoziSmsRequestMapper.TryRecipient(message.To, out var recipient))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Sendozi requires one Nigerian mobile number in international format.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.Sender : message.From;
        if (!SendoziSmsRequestMapper.ValidSender(sender))
            return SmsSendResult.Failed(Name, "invalid_sender", "Sendozi requires an approved sender ID of at most 11 characters.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "Sendozi requires message text.");

        using var request = SendoziSmsRequestMapper.CreateRequest(message, options, sender, recipient);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Sendozi, request, Name, "Sendozi",
            (body, status) => SendoziSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
