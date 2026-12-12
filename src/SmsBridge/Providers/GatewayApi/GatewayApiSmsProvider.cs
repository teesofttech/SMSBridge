using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.GatewayApi;

internal sealed class GatewayApiSmsProvider(string name, GatewayApiOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.GatewayApi;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!GatewayApiSmsRequestMapper.TryRecipient(message.To, out var recipient))
            return SmsSendResult.Failed(Name, "invalid_recipient", "GatewayAPI requires one international recipient of at most 15 digits.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (!GatewayApiSmsRequestMapper.ValidSender(sender))
            return SmsSendResult.Failed(Name, "invalid_sender", "GatewayAPI requires a sender of 3 to 18 characters.");
        if (string.IsNullOrWhiteSpace(message.Body) || message.Body.EnumerateRunes().Count() > 39015)
            return SmsSendResult.Failed(Name, "invalid_message", "GatewayAPI requires message text of at most 39015 characters.");

        using var request = GatewayApiSmsRequestMapper.CreateRequest(message, options, sender, recipient);
        request.Headers.Authorization = new AuthenticationHeaderValue("Token", options.ApiToken);
        using var client = factory.CreateClient(HttpClientNames.GatewayApi);
        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            string body;
            try
            {
                body = await response.Content.ReadAsStringAsync(cancellationToken);
            }
            catch (InvalidOperationException error) when (error.InnerException is ArgumentException)
            {
                // Keep HTTP classification even if the provider declares an unsupported charset.
                return GatewayApiSmsResponseMapper.Map(Name, default, status, recipient);
            }
            try
            {
                using var json = JsonDocument.Parse(body);
                return GatewayApiSmsResponseMapper.Map(Name, json.RootElement, status, recipient);
            }
            catch (JsonException)
            {
                return GatewayApiSmsResponseMapper.Map(Name, default, status, recipient);
            }
        }
        catch (HttpRequestException error)
        {
            return SmsSendResult.Failed(Name, null, "GatewayAPI HTTP request failed.", isTransient: true,
                mayHaveBeenAccepted: error.HttpRequestError != HttpRequestError.NameResolutionError);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SmsSendResult.Failed(Name, null, "GatewayAPI HTTP request timed out.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
    }
}
