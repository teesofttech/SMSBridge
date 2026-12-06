using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Gupshup;

internal sealed class GupshupSmsProvider(
    string name, GupshupOptions options, IHttpClientFactory httpClientFactory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Gupshup;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        // Gupshup accepts both separators for bulk sends.
        if (message.To.Contains(',') || message.To.Contains('|'))
        {
            return SmsSendResult.Failed(Name, "recipient_list_rejected",
                "Gupshup requires a single recipient per SMSBridge send.");
        }

        using var request = GupshupSmsRequestMapper.CreateRequest(message, options);
        using var client = httpClientFactory.CreateClient(HttpClientNames.Gupshup);
        // Headers-only completion limits HttpClient.Timeout to the headers on its own.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(client.Timeout);

        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
                return GupshupSmsResponseMapper.FromHttpError(Name, (int)response.StatusCode);

            await response.Content.LoadIntoBufferAsync(client.MaxResponseContentBufferSize, timeout.Token);
            var body = await response.Content.ReadAsStringAsync(timeout.Token);
            return GupshupSmsResponseMapper.FromResponse(Name, body);
        }
        catch (HttpRequestException)
        {
            return SmsSendResult.Failed(Name, null, "Gupshup HTTP request failed.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SmsSendResult.Failed(Name, null, "Gupshup HTTP request timed out.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
    }
}
