using System.Text;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Kaleyra;

internal sealed class KaleyraSmsProvider(string name, KaleyraOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Kaleyra;
    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!KaleyraSmsRequestMapper.IsE164(message.To))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Kaleyra requires an E.164 recipient.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (string.IsNullOrWhiteSpace(sender) || sender.Any(char.IsControl))
            return SmsSendResult.Failed(Name, "invalid_sender", "Kaleyra requires a valid sender.");
        if (string.IsNullOrWhiteSpace(message.Body) || message.Body.EnumerateRunes().Count() > 4000)
            return SmsSendResult.Failed(Name, "invalid_message", "Kaleyra SMS text must contain 1 to 4000 characters.");
        using var request = KaleyraSmsRequestMapper.CreateRequest(message, options, sender);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Kaleyra, request, Name, "Kaleyra",
            (body, status) => KaleyraSmsResponseMapper.Map(Name, body, status, message.To), cancellationToken);
    }
}
