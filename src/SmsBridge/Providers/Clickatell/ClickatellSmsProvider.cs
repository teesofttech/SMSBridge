using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Clickatell;

internal sealed class ClickatellSmsProvider(string name, ClickatellOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Clickatell;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!ClickatellSmsRequestMapper.TryRecipient(message.To, out var recipient))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Clickatell requires one international recipient of 7 to 15 digits.");
        var from = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (from is not null && !ClickatellSmsRequestMapper.ValidFrom(from))
            return SmsSendResult.Failed(Name, "invalid_sender", "Clickatell requires a sender without surrounding whitespace.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "Clickatell requires message text.");

        using var request = ClickatellSmsRequestMapper.CreateRequest(message, options, from, recipient);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Clickatell, request, Name, "Clickatell",
            (body, status) => ClickatellSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
