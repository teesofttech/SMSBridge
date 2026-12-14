using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.SmsBoosting;

internal sealed class SmsBoostingSmsProvider(string name, SmsBoostingOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.SmsBoosting;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!SmsBoostingSmsRequestMapper.TryRecipient(message.To, out var recipient))
            return SmsSendResult.Failed(Name, "invalid_recipient", "SMSBoosting requires one E.164 recipient without a leading plus.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "SMSBoosting requires message text.");

        using var request = SmsBoostingSmsRequestMapper.CreateRequest(message, options, recipient);
        using var client = factory.CreateClient(HttpClientNames.SmsBoosting);
        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var body = await ProviderBody.TryReadAsync(response.Content, cancellationToken);
            return SmsBoostingSmsResponseMapper.Map(Name, (int)response.StatusCode, body);
        }
        catch (HttpRequestException error)
        {
            return SmsSendResult.Failed(Name, null, "SMSBoosting HTTP request failed.", isTransient: true,
                mayHaveBeenAccepted: error.HttpRequestError != HttpRequestError.NameResolutionError);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SmsSendResult.Failed(Name, null, "SMSBoosting HTTP request timed out.", isTransient: true,
                mayHaveBeenAccepted: true);
        }
    }
}
