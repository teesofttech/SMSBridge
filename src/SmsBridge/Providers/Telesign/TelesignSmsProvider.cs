using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Telesign;

internal sealed class TelesignSmsProvider(string name, TelesignOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Telesign;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TelesignSmsRequestMapper.TryPhoneNumber(message.To, out var phoneNumber))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Telesign requires one international phone number of at most 15 digits.");
        if (string.IsNullOrWhiteSpace(message.Body) || message.Body.Length > TelesignSmsRequestMapper.MaxMessageLength)
            return SmsSendResult.Failed(Name, "invalid_message", "Telesign requires message text of at most 1600 characters.");

        using var request = TelesignSmsRequestMapper.CreateRequest(message, options, phoneNumber);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Telesign, request, Name, "Telesign",
            (body, status) => TelesignSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
