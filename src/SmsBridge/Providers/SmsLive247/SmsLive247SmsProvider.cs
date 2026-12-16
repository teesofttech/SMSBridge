using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.SmsLive247;

internal sealed class SmsLive247SmsProvider(string name, SmsLive247Options options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.SmsLive247;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!SmsLive247SmsRequestMapper.TryRecipient(message.To, out var recipient))
            return SmsSendResult.Failed(Name, "invalid_recipient", "SMSLive247 requires one international recipient of 7 to 15 digits.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.SenderId : message.From;
        if (!SmsLive247SmsRequestMapper.ValidSender(sender))
            return SmsSendResult.Failed(Name, "invalid_sender", "SMSLive247 requires a sender ID without surrounding whitespace.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "SMSLive247 requires message text.");

        using var request = SmsLive247SmsRequestMapper.CreateRequest(message, options, sender, recipient);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.SmsLive247, request, Name, "SMSLive247",
            (body, status) => SmsLive247SmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
