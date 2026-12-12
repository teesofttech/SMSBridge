using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Sendchamp;

internal sealed class SendchampSmsProvider(string name, SendchampOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Sendchamp;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!SendchampSmsRequestMapper.TryRecipient(message.To, out var recipient))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Sendchamp requires one international recipient of at most 15 digits.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.Sender : message.From;
        if (!SendchampSmsRequestMapper.ValidSender(sender))
            return SmsSendResult.Failed(Name, "invalid_sender", "Sendchamp requires an approved sender name without surrounding whitespace.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "Sendchamp requires message text.");

        using var request = SendchampSmsRequestMapper.CreateRequest(message, options, sender, recipient);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Sendchamp, request, Name, "Sendchamp",
            (body, status) => SendchampSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
