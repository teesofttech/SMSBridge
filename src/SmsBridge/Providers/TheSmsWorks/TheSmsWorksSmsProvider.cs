using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.TheSmsWorks;

internal sealed class TheSmsWorksSmsProvider(string name, TheSmsWorksOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.TheSmsWorks;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TheSmsWorksSmsRequestMapper.TryDestination(message.To, out var destination))
            return SmsSendResult.Failed(Name, "invalid_destination", "The SMS Works requires one international destination of at most 15 digits.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.Sender : message.From;
        if (!TheSmsWorksSmsRequestMapper.ValidSender(sender))
            return SmsSendResult.Failed(Name, "invalid_sender",
                "The SMS Works requires a sender of 3 to 11 letters or digits, or a numeric sender of up to 15 digits.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "The SMS Works requires message text.");

        using var request = TheSmsWorksSmsRequestMapper.CreateRequest(message, options, sender, destination);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.TheSmsWorks, request, Name, "The SMS Works",
            (body, status) => TheSmsWorksSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
