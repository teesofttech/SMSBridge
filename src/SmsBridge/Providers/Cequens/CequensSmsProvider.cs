using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Cequens;

internal sealed class CequensSmsProvider(string name, CequensOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Cequens;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (string.IsNullOrWhiteSpace(sender) || sender.Any(char.IsControl))
            return SmsSendResult.Failed(Name, "invalid_sender", "Cequens requires a valid sender.");
        if (!CequensSmsRequestMapper.IsSingleRecipient(message.To))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Cequens requires one E.164 recipient.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "Cequens requires non-empty SMS text.");
        using var request = CequensSmsRequestMapper.CreateRequest(message, options, sender);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Cequens, request, Name, "Cequens",
            (body, status) => CequensSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
