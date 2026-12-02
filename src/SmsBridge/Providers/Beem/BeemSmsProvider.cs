using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Beem;

internal sealed class BeemSmsProvider(string name, BeemOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Beem;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        using var request = BeemSmsRequestMapper.CreateRequest(message, options);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Beem, request, Name, "Beem",
            (body, status) => BeemSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
