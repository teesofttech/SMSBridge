using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.FireText;

internal sealed class FireTextSmsProvider(string name, FireTextOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.FireText;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!FireTextSmsRequestMapper.TryRecipient(message.To, out var recipient))
            return SmsSendResult.Failed(Name, "invalid_recipient", "FireText requires one international recipient of at most 15 digits.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (!FireTextSmsRequestMapper.ValidSender(sender))
            return SmsSendResult.Failed(Name, "invalid_sender", "FireText requires a sender of 3 to 11 letters or digits.");
        if (string.IsNullOrWhiteSpace(message.Body) || message.Body.Length > FireTextSmsRequestMapper.MaxMessageLength)
            return SmsSendResult.Failed(Name, "invalid_message", "FireText requires message text of at most 612 characters.");

        using var request = FireTextSmsRequestMapper.CreateRequest(message, options, sender, recipient);
        using var client = factory.CreateClient(HttpClientNames.FireText);
        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var header = response.Headers.TryGetValues("X-Message", out var values) ? values.FirstOrDefault() : null;
            var body = await ProviderBody.TryReadAsync(response.Content, cancellationToken);
            return FireTextSmsResponseMapper.Map(Name, (int)response.StatusCode, body, header);
        }
        catch (HttpRequestException error)
        {
            return SmsSendResult.Failed(Name, null, "FireText HTTP request failed.", isTransient: true,
                mayHaveBeenAccepted: error.HttpRequestError != HttpRequestError.NameResolutionError);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SmsSendResult.Failed(Name, null, "FireText HTTP request timed out.", isTransient: true, mayHaveBeenAccepted: true);
        }
    }
}
