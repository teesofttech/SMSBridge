using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.XCall;

internal sealed class XCallSmsProvider(
    string name, XCallOptions options, IHttpClientFactory httpClientFactory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.XCall;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        using var request = XCallSmsRequestMapper.CreateRequest(message, options);
        using var client = httpClientFactory.CreateClient(HttpClientNames.XCall);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return XCallSmsResponseMapper.FromHttpError(Name, (int)response.StatusCode);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return XCallSmsResponseMapper.FromResponse(Name, message.To, body);
        }
        catch (HttpRequestException)
        {
            return SmsSendResult.Failed(Name, null, "XCall HTTP request failed.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SmsSendResult.Failed(Name, null, "XCall HTTP request timed out.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
    }
}
