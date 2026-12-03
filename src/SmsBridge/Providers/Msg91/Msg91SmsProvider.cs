using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Msg91;

internal sealed class Msg91SmsProvider(string name, Msg91Options options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Msg91;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!string.IsNullOrWhiteSpace(message.From))
            return SmsSendResult.Failed(Name, "unsupported_sender", "MSG91 template SMS uses the sender configured on the template.");
        if (message.Metadata is { Count: > 0 })
            return SmsSendResult.Failed(Name, "unsupported_metadata", "MSG91 supports only the configured body template variable.");
        if (!Msg91SmsRequestMapper.IsSingleRecipient(message.To))
            return SmsSendResult.Failed(Name, "invalid_recipient", "MSG91 requires one E.164 recipient.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "MSG91 requires a non-empty template variable value.");
        using var request = Msg91SmsRequestMapper.CreateRequest(message, options);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Msg91, request, Name, "MSG91",
            (body, status) => Msg91SmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
