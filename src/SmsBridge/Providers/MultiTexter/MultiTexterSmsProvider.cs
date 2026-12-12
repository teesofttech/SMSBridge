using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.MultiTexter;

internal sealed class MultiTexterSmsProvider(string name, MultiTexterOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.MultiTexter;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!MultiTexterSmsRequestMapper.TryRecipient(message.To, out var recipient))
            return SmsSendResult.Failed(Name, "invalid_recipient", "MultiTexter requires one international recipient of at most 15 digits.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.SenderName : message.From;
        if (!MultiTexterSmsRequestMapper.ValidSender(sender))
            return SmsSendResult.Failed(Name, "invalid_sender", "MultiTexter requires a sender name of at most 11 characters.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "MultiTexter requires message text.");

        using var request = MultiTexterSmsRequestMapper.CreateRequest(message, options, sender, recipient);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.MultiTexter, request, Name, "MultiTexter",
            (body, status) => MultiTexterSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
