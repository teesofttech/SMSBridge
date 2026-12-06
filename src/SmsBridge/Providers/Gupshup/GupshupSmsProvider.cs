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
        // Gupshup reads a comma in "send_to" as a recipient list, so a comma here would
        // fan one SmsMessage out to several phones and bill for each of them.
        if (message.To.Contains(','))
        {
            return SmsSendResult.Failed(Name, "recipient_list_rejected",
                "Gupshup reads a comma in the recipient as a recipient list.");
        }

        using var request = GupshupSmsRequestMapper.CreateRequest(message, options);
        using var client = httpClientFactory.CreateClient(HttpClientNames.Gupshup);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return GupshupSmsResponseMapper.FromHttpError(Name, (int)response.StatusCode);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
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
