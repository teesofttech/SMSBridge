using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using SmsBridge.Abstractions;

namespace SmsBridge.Internal.Http;

internal static class JsonSmsSender
{
    internal static HttpRequestMessage CreateRequest<T>(string url, T payload)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(payload) };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }

    internal static async Task<SmsSendResult> SendAsync(
        IHttpClientFactory factory, string clientName, HttpRequestMessage request, string providerName,
        string displayName, Func<JsonElement, int, SmsSendResult?> mapResponse, CancellationToken cancellationToken)
    {
        using var client = factory.CreateClient(clientName);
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
                // An unsupported charset makes the body unreadable. Keep the HTTP status
                // and let the adapter classify it just like a malformed JSON response.
                body = string.Empty;
            }
            var result = ReadResponse(body, status, mapResponse);
            if (result is not null)
                return result;

            if (response.IsSuccessStatusCode)
                return ProviderResponseFailures.InvalidSuccessResponse(providerName, displayName);

            var ambiguous = status == 408 || status >= 500;
            return SmsSendResult.Failed(providerName, status.ToString(CultureInfo.InvariantCulture),
                $"{displayName} returned HTTP {status}.", isTransient: ambiguous || status == 429,
                mayHaveBeenAccepted: ambiguous);
        }
        catch (HttpRequestException error)
        {
            return SmsSendResult.Failed(providerName, null, $"{displayName} HTTP request failed.",
                isTransient: true, mayHaveBeenAccepted: error.HttpRequestError != HttpRequestError.NameResolutionError);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SmsSendResult.Failed(providerName, null, $"{displayName} HTTP request timed out.",
                isTransient: true, mayHaveBeenAccepted: true);
        }
    }

    private static SmsSendResult? ReadResponse(string body, int status, Func<JsonElement, int, SmsSendResult?> mapResponse)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return mapResponse(document.RootElement, status);
        }
        catch (JsonException)
        {
            return mapResponse(default, status);
        }
    }
}
