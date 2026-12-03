using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.MNotify;

internal sealed class MNotifySmsProvider(string name, MNotifyOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.MNotify;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.Sender : message.From;
        if (string.IsNullOrWhiteSpace(sender) || sender.Length > 11)
            return SmsSendResult.Failed(Name, "invalid_sender", "mNotify requires a sender of at most 11 characters.");

        using var request = MNotifySmsRequestMapper.CreateRequest(message, options, sender);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.MNotify, request, Name, "mNotify",
            (body, status) => MNotifySmsResponseMapper.Map(Name, body, status, message.To), cancellationToken);
    }
}
