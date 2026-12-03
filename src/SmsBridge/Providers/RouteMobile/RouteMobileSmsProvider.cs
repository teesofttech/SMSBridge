using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.RouteMobile;

internal sealed class RouteMobileSmsProvider(string name, RouteMobileOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.RouteMobile;
    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var recipient = RouteMobileSmsRequestMapper.Recipient(message.To);
        if (recipient is null) return SmsSendResult.Failed(Name, "invalid_recipient", "Route Mobile requires an international recipient number.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (!RouteMobileSmsRequestMapper.ValidSender(sender)) return SmsSendResult.Failed(Name, "invalid_sender", "Route Mobile requires a valid sender.");
        using var request = RouteMobileSmsRequestMapper.CreateRequest(message, options, recipient);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.RouteMobile, request, Name, "Route Mobile",
            (body, status) => RouteMobileSmsResponseMapper.Map(Name, body, status, recipient), cancellationToken);
    }
}
