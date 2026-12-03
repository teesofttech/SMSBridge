using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Taqnyat;

internal sealed class TaqnyatSmsProvider(string name, TaqnyatOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Taqnyat;
    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var recipient = TaqnyatSmsRequestMapper.Recipient(message.To);
        if (recipient is null) return SmsSendResult.Failed(Name, "invalid_recipient", "Taqnyat requires an international recipient number.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (sender.Any(char.IsControl)) return SmsSendResult.Failed(Name, "invalid_sender", "Taqnyat sender contains invalid characters.");
        using var request = TaqnyatSmsRequestMapper.CreateRequest(message, options, recipient);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Taqnyat, request, Name, "Taqnyat",
            (body, status) => TaqnyatSmsResponseMapper.Map(Name, body, status, recipient), cancellationToken);
    }
}
