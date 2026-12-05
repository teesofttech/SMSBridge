using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Semaphore;

internal sealed class SemaphoreSmsProvider(
    string name, SemaphoreOptions options, IHttpClientFactory httpClientFactory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Semaphore;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        // Semaphore reads a comma in "number" as a recipient list, so a comma here would
        // fan one SmsMessage out to several phones and bill for each of them.
        if (message.To.Contains(','))
        {
            return SmsSendResult.Failed(Name, "recipient_list_rejected",
                "Semaphore reads a comma in the recipient as a recipient list.");
        }

        using var request = SemaphoreSmsRequestMapper.CreateRequest(message, options);
        using var client = httpClientFactory.CreateClient(HttpClientNames.Semaphore);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return SemaphoreSmsResponseMapper.FromHttpError(Name, (int)response.StatusCode);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return SemaphoreSmsResponseMapper.FromResponse(Name, body);
        }
        catch (HttpRequestException)
        {
            return SmsSendResult.Failed(Name, null, "Semaphore HTTP request failed.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SmsSendResult.Failed(Name, null, "Semaphore HTTP request timed out.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
    }
}
