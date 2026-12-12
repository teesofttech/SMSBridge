using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Hubtel;

internal sealed class HubtelSmsProvider(string name, HubtelOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Hubtel;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (string.IsNullOrWhiteSpace(sender) || sender.Length > 11)
            return SmsSendResult.Failed(Name, "invalid_sender", "Hubtel requires a sender of at most 11 characters.");
        using var request = HubtelSmsRequestMapper.CreateRequest(message, options, sender);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Hubtel, request, Name, "Hubtel",
            (body, status) => HubtelSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
