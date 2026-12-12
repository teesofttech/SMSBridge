using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.BulkSmsNigeria;

internal sealed class BulkSmsNigeriaSmsProvider(string name, BulkSmsNigeriaOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.BulkSmsNigeria;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!BulkSmsNigeriaSmsRequestMapper.TryRecipient(message.To, out var recipient))
            return SmsSendResult.Failed(Name, "invalid_recipient", "BulkSMSNigeria requires one international recipient of at most 15 digits.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (!BulkSmsNigeriaSmsRequestMapper.ValidSender(sender))
            return SmsSendResult.Failed(Name, "invalid_sender", "BulkSMSNigeria requires a sender ID of at most 11 characters.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "BulkSMSNigeria requires message text.");

        using var request = BulkSmsNigeriaSmsRequestMapper.CreateRequest(message, options, sender, recipient);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.BulkSmsNigeria, request, Name, "BulkSMSNigeria",
            (body, status) => BulkSmsNigeriaSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
