using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Telerivet;

internal sealed class TelerivetSmsProvider(string name, TelerivetOptions options, IHttpClientFactory httpClientFactory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Telerivet;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TelerivetSmsRequestMapper.IsSingleRecipient(message.To))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Telerivet requires one recipient phone number.");

        using var request = TelerivetSmsRequestMapper.CreateRequest(message, options);
        using var client = httpClientFactory.CreateClient(HttpClientNames.Telerivet);
        // Keep the client timeout across headers and the response body.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(client.Timeout);

        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await ProviderBody.TryReadErrorAsync(response, client, timeout.Token, cancellationToken);
                return TelerivetSmsResponseMapper.FromHttpError(Name, (int)response.StatusCode, errorBody);
            }

            await response.Content.LoadIntoBufferAsync(client.MaxResponseContentBufferSize, timeout.Token);
            var body = await ProviderBody.TryReadAsync(response.Content, timeout.Token);
            return TelerivetSmsResponseMapper.FromResponse(Name, body);
        }
        catch (HttpRequestException)
        {
            return SmsSendResult.Failed(Name, null, "Telerivet HTTP request failed.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SmsSendResult.Failed(Name, null, "Telerivet HTTP request timed out.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
    }
}
