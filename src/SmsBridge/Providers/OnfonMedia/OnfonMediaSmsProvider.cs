using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.OnfonMedia;

internal sealed class OnfonMediaSmsProvider(string name, OnfonMediaOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.OnfonMedia;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OnfonMediaSmsRequestMapper.TryRecipient(message.To, out var number))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Onfon Media requires one mobile number with its country code, such as 254703012012.");
        var senderId = string.IsNullOrWhiteSpace(message.From) ? options.SenderId : message.From;
        if (!OnfonMediaSmsRequestMapper.ValidSenderId(senderId))
            return SmsSendResult.Failed(Name, "invalid_sender", "Onfon Media requires an approved sender ID.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "Onfon Media requires message text.");

        using var request = OnfonMediaSmsRequestMapper.CreateRequest(message, options, senderId, number);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.OnfonMedia, request, Name, "Onfon Media",
            (body, status) => OnfonMediaSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
