using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Textbelt;

internal sealed class TextbeltSmsProvider(string name, TextbeltOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Textbelt;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        using var request = TextbeltSmsRequestMapper.CreateRequest(message, options);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Textbelt, request, Name, "Textbelt",
            (body, status) => TextbeltSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
