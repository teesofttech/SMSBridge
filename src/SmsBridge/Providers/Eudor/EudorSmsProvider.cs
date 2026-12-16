using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Eudor;

internal sealed class EudorSmsProvider(string name, EudorOptions options, IHttpClientFactory factory) : ISmsProvider
{
    private readonly string _endpoint = EudorSmsRequestMapper.Endpoint(options.BaseUrl);

    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Eudor;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!EudorSmsRequestMapper.TryRecipient(message.To, out var recipient))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Eudor requires one international recipient of 7 to 15 digits.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.SenderId : message.From;
        if (!EudorSmsRequestMapper.ValidSender(sender))
            return SmsSendResult.Failed(Name, "invalid_sender", "Eudor requires an approved sender ID without surrounding whitespace.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "Eudor requires message text.");

        using var request = EudorSmsRequestMapper.CreateRequest(_endpoint, message, options, sender, recipient);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Eudor, request, Name, "Eudor",
            (body, status) => EudorSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
