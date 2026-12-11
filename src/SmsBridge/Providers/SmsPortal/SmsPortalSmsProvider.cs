using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.SmsPortal;

internal sealed class SmsPortalSmsProvider(string name, SmsPortalOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.SmsPortal;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var digits = message.To.StartsWith('+') ? message.To[1..] : message.To;
        if (digits.Length is < 7 or > 15 || !digits.All(char.IsAsciiDigit) || digits[0] == '0')
            return SmsSendResult.Failed(Name, "invalid_recipient", "SMSPortal requires one international recipient number.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (sender.Length > 11)
            return SmsSendResult.Failed(Name, "invalid_sender", "SMSPortal sender IDs must not exceed 11 characters.");
        if (message.Metadata?.TryGetValue("customerId", out var customerId) == true && customerId.Length > 100)
            return SmsSendResult.Failed(Name, "invalid_customer_id", "SMSPortal customerId must not exceed 100 characters.");

        var submitting = false;
        using var client = factory.CreateClient(HttpClientNames.SmsPortal);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(client.Timeout);
        try
        {
            using var auth = new HttpRequestMessage(HttpMethod.Post, "https://rest.smsportal.com/Authentication");
            auth.Headers.Authorization = new AuthenticationHeaderValue("Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.ClientId}:{options.ApiSecret}")));
            auth.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var authResponse = await client.SendAsync(auth, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!authResponse.IsSuccessStatusCode)
                return SmsPortalSmsResponseMapper.FromHttpError(Name, (int)authResponse.StatusCode, authentication: true);
            await authResponse.Content.LoadIntoBufferAsync(client.MaxResponseContentBufferSize, timeout.Token);
            var authBody = await ReadBodyAsync(authResponse.Content, timeout.Token);
            if (authBody is null)
                return AuthInvalid();
            using var document = JsonDocument.Parse(authBody);
            var body = document.RootElement;
            var token = body.Text("token");
            var scheme = body.Text("schema");
            var expiry = body.Field("expiresInMinutes");
            if (string.IsNullOrWhiteSpace(token) || !token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '_' or '~' or '+' or '/' or '=') ||
                string.IsNullOrWhiteSpace(scheme) || !scheme.All(char.IsAsciiLetter) ||
                expiry.ValueKind != JsonValueKind.Number || !expiry.TryGetInt32(out var minutes) || minutes <= 0)
                return AuthInvalid();

            using var request = SmsPortalSmsRequestMapper.CreateRequest(message, options, scheme, token);
            submitting = true;
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
                return SmsPortalSmsResponseMapper.FromHttpError(Name, (int)response.StatusCode);
            await response.Content.LoadIntoBufferAsync(client.MaxResponseContentBufferSize, timeout.Token);
            var responseBody = await ReadBodyAsync(response.Content, timeout.Token);
            return SmsPortalSmsResponseMapper.FromResponse(Name, responseBody ?? string.Empty);
        }
        catch (JsonException) { return AuthInvalid(); }
        catch (HttpRequestException)
        {
            return SmsSendResult.Failed(Name, null, "SMSPortal HTTP request failed.", isTransient: true, mayHaveBeenAccepted: submitting);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SmsSendResult.Failed(Name, null, "SMSPortal HTTP request timed out.", isTransient: true, mayHaveBeenAccepted: submitting);
        }
    }

    private static async Task<string?> ReadBodyAsync(HttpContent content, CancellationToken cancellationToken)
    {
        try
        {
            return await content.ReadAsStringAsync(cancellationToken);
        }
        catch (InvalidOperationException error) when (error.InnerException is ArgumentException)
        {
            // An unsupported response charset is an unreadable acknowledgement, not a send exception.
            return null;
        }
    }

    private SmsSendResult AuthInvalid() => SmsSendResult.Failed(Name, "auth_invalid_response",
        "SMSPortal returned an invalid authentication response before SMS submission.", isTransient: true);
}
