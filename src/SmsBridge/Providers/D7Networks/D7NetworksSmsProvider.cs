using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.D7Networks;

internal sealed class D7NetworksSmsProvider(string name, D7NetworksOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.D7Networks;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (string.IsNullOrWhiteSpace(sender) || sender.Any(char.IsControl))
            return SmsSendResult.Failed(Name, "invalid_sender", "D7 Networks requires a valid sender.");
        if (!D7NetworksSmsRequestMapper.IsSingleRecipient(message.To))
            return SmsSendResult.Failed(Name, "invalid_recipient", "D7 Networks requires one E.164 recipient.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "D7 Networks requires non-empty SMS text.");
        using var request = D7NetworksSmsRequestMapper.CreateRequest(message, options, sender);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.D7Networks, request, Name, "D7 Networks",
            (body, status) => D7NetworksSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
