using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.CmCom;

internal sealed class CmComSmsProvider(string name, CmComOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.CmCom;
    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!CmComSmsRequestMapper.IsE164(message.To))
            return SmsSendResult.Failed(Name, "invalid_recipient", "CM.com requires an E.164 recipient.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (string.IsNullOrWhiteSpace(sender) || sender.Any(char.IsControl))
            return SmsSendResult.Failed(Name, "invalid_sender", "CM.com requires a valid sender.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "CM.com requires non-empty SMS text.");
        var recipient = "00" + message.To[1..];
        var reference = Guid.NewGuid().ToString("N");
        using var request = CmComSmsRequestMapper.CreateRequest(message, options, sender, recipient, reference);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.CmCom, request, Name, "CM.com",
            (body, status) => CmComSmsResponseMapper.Map(Name, body, status, recipient, reference), cancellationToken);
    }
}
