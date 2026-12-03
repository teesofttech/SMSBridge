using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.BulkSms;

internal sealed class BulkSmsSmsProvider(string name, BulkSmsOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.BulkSms;
    public Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!BulkSmsSmsRequestMapper.IsRecipient(message.To))
            return Task.FromResult(SmsSendResult.Failed(Name, "invalid_recipient", "BulkSMS requires an E.164 recipient."));
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (sender?.Any(char.IsControl) == true)
            return Task.FromResult(SmsSendResult.Failed(Name, "invalid_sender", "BulkSMS sender contains invalid characters."));
        return SendCoreAsync(message, cancellationToken);
    }
    private async Task<SmsSendResult> SendCoreAsync(SmsMessage message, CancellationToken cancellationToken)
    {
        using var request = BulkSmsSmsRequestMapper.CreateRequest(message, options);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.BulkSms, request, Name, "BulkSMS",
            (body, status) => BulkSmsSmsResponseMapper.Map(Name, body, status, message.To), cancellationToken);
    }
}
