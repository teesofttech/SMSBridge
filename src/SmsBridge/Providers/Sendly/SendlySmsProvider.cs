using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Sendly;

internal sealed class SendlySmsProvider(string name, SendlyOptions options, IHttpClientFactory httpClientFactory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Sendly;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!SendlySmsRequestMapper.IsSingleRecipient(message.To))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Sendly requires one recipient phone number.");
        var idempotencyKey = SendlySmsRequestMapper.ResolveIdempotencyKey(message);
        if (idempotencyKey is null)
        {
            return SmsSendResult.Failed(Name, "invalid_idempotency_key",
                "Sendly idempotencyKey metadata must be 1-255 visible ASCII characters.");
        }

        using var request = SendlySmsRequestMapper.CreateRequest(message, options, idempotencyKey);
        using var client = httpClientFactory.CreateClient(HttpClientNames.Sendly);
        // Keep the client timeout across headers and the response body.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(client.Timeout);

        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await ProviderBody.TryReadErrorAsync(response, client, timeout.Token, cancellationToken);
                return SendlySmsResponseMapper.FromHttpError(Name, (int)response.StatusCode, errorBody);
            }

            await response.Content.LoadIntoBufferAsync(client.MaxResponseContentBufferSize, timeout.Token);
            var body = await ProviderBody.TryReadAsync(response.Content, timeout.Token);
            return SendlySmsResponseMapper.FromResponse(Name, body);
        }
        catch (HttpRequestException)
        {
            return SmsSendResult.Failed(Name, null, "Sendly HTTP request failed.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SmsSendResult.Failed(Name, null, "Sendly HTTP request timed out.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
    }
}
