using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SmsBridge.Abstractions;

namespace SmsBridge.Internal.Http;

/// <summary>Settings for an OAuth 2.0 client-credentials token endpoint that takes HTTP Basic client authentication.</summary>
internal sealed record ClientCredentialsEndpoint(
    string DisplayName, string ClientName, string TokenUrl, bool AcceptStringExpiry = false);

/// <summary>
/// Acquires and caches one OAuth 2.0 client-credentials bearer token per provider instance,
/// renewing it ten seconds before it expires.
/// </summary>
internal sealed class ClientCredentialsTokenProvider(string name, ClientCredentialsEndpoint endpoint,
    string clientId, string clientSecret, IHttpClientFactory factory, TimeProvider timeProvider) : IDisposable
{
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private CachedToken? _cached;

    internal async Task<TokenResult> GetAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cached = Volatile.Read(ref _cached);
        if (IsUsable(cached))
            return new(cached!.Value, null);

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            cached = Volatile.Read(ref _cached);
            if (IsUsable(cached))
                return new(cached!.Value, null);

            // Start the lifetime before the request, so network delay cannot extend it.
            var issuedAt = timeProvider.GetTimestamp();
            using var client = factory.CreateClient(endpoint.ClientName);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint.TokenUrl)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials"
                })
            };
            var credentials = Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(credentials));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                return Failure("oauth_" + status.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    status is 408 or 429 or >= 500);
            }

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var body = document.RootElement;
            if (body.ValueKind != JsonValueKind.Object ||
                !body.TryGetProperty("access_token", out var token) || token.ValueKind != JsonValueKind.String ||
                token.GetString() is not { Length: > 0 } value ||
                // A bearer token is an ASCII token, not arbitrary header text.
                !IsBearerToken(value) ||
                !body.TryGetProperty("token_type", out var type) || type.ValueKind != JsonValueKind.String ||
                !string.Equals(type.GetString(), "Bearer", StringComparison.OrdinalIgnoreCase) ||
                !body.TryGetProperty("expires_in", out var expiry) || !TryReadExpiry(expiry, out var seconds) ||
                seconds <= 10)
                return Failure("oauth_invalid_response", true);

            cached = new(value, issuedAt, TimeSpan.FromSeconds(seconds - 10));
            if (!IsUsable(cached))
                return Failure("oauth_invalid_response", true);
            Volatile.Write(ref _cached, cached);
            return new(value, null);
        }
        catch (JsonException)
        {
            return Failure("oauth_invalid_response", true);
        }
        catch (InvalidOperationException error) when (error.InnerException is ArgumentException)
        {
            // An unsupported charset makes the token body unreadable, as in JsonSmsSender.
            return Failure("oauth_invalid_response", true);
        }
        catch (HttpRequestException)
        {
            return Failure("oauth_http_failure", true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Failure("oauth_timeout", true);
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    internal void Invalidate(string token)
    {
        var cached = Volatile.Read(ref _cached);
        if (cached?.Value == token)
            Interlocked.CompareExchange(ref _cached, null, cached);
    }

    private bool TryReadExpiry(JsonElement expiry, out int seconds)
    {
        seconds = 0;
        if (expiry.ValueKind == JsonValueKind.Number)
            return expiry.TryGetInt32(out seconds);
        // Some providers document expires_in as a JSON string of digits.
        return endpoint.AcceptStringExpiry && expiry.ValueKind == JsonValueKind.String &&
            expiry.GetString() is { Length: > 0 and <= 9 } text && text.All(char.IsAsciiDigit) &&
            int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out seconds);
    }

    private bool IsUsable(CachedToken? cached) => cached is not null &&
        timeProvider.GetElapsedTime(cached.IssuedAt) < cached.RefreshAfter;

    private static bool IsBearerToken(string value)
    {
        var padding = false;
        foreach (var c in value)
        {
            if (c == '=') { padding = true; continue; }
            if (padding || !(char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '_' or '~' or '+' or '/'))
                return false;
        }
        return value[0] != '=';
    }

    // Token requests cannot submit an SMS. Failover on transient auth failure is safe.
    private TokenResult Failure(string code, bool transient) => new(null,
        SmsSendResult.Failed(name, code, $"{endpoint.DisplayName} OAuth authentication failed before SMS submission.",
            isTransient: transient));

    public void Dispose() => _refreshLock.Dispose();

    internal sealed record TokenResult(string? Token, SmsSendResult? Failure);
    private sealed record CachedToken(string Value, long IssuedAt, TimeSpan RefreshAfter);
}
