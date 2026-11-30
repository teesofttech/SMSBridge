using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.KudiSms;

internal sealed class KudiSmsSmsProvider(
    string name, KudiSmsOptions options, IHttpClientFactory httpClientFactory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.KudiSms;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        var recipient = message.To.StartsWith('+') ? message.To[1..] : message.To;
        if (recipient.Length is 0 or > 15 || recipient[0] == '0' || !recipient.All(char.IsAsciiDigit))
            return SmsSendResult.Failed(Name, "invalid_recipient", "KudiSMS requires one international recipient number.");

        using var request = KudiSmsRequestMapper.CreateRequest(message, options, recipient);
        using var client = httpClientFactory.CreateClient(HttpClientNames.KudiSms);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return KudiSmsResponseMapper.FromResponse(Name, recipient, (int)response.StatusCode, body);
        }
        catch (HttpRequestException)
        {
            return SmsSendResult.Failed(Name, null, "KudiSMS HTTP request failed.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SmsSendResult.Failed(Name, null, "KudiSMS HTTP request timed out.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
    }
}
