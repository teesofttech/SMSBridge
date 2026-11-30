using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Voicebip;

internal sealed class VoicebipSmsProvider(
    string name, VoicebipOptions options, IHttpClientFactory httpClientFactory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Voicebip;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        using var request = VoicebipSmsRequestMapper.CreateRequest(message, options);
        using var client = httpClientFactory.CreateClient(HttpClientNames.Voicebip);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return response.IsSuccessStatusCode
                ? VoicebipSmsResponseMapper.FromResponse(Name, body)
                : VoicebipSmsResponseMapper.FromHttpError(Name, (int)response.StatusCode, body);
        }
        catch (HttpRequestException)
        {
            return SmsSendResult.Failed(Name, null, "Voicebip HTTP request failed.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SmsSendResult.Failed(Name, null, "Voicebip HTTP request timed out.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
    }
}
