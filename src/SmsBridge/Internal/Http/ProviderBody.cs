namespace SmsBridge.Internal.Http;

internal static class ProviderBody
{
    /// <summary>Reads a buffered body, returning null when its declared charset is unsupported.</summary>
    internal static async Task<string?> TryReadAsync(HttpContent content, CancellationToken cancellationToken)
    {
        try
        {
            return await content.ReadAsStringAsync(cancellationToken);
        }
        catch (InvalidOperationException error) when (error.InnerException is ArgumentException)
        {
            // An unsupported response charset is an unreadable body, not a send exception.
            return null;
        }
    }

    /// <summary>
    /// Reads an HTTP error body. The body only refines the error code, so a failed read must not
    /// turn a definite HTTP rejection into an ambiguous transport failure.
    /// </summary>
    internal static async Task<string?> TryReadErrorAsync(HttpResponseMessage response, HttpClient client,
        CancellationToken timeoutToken, CancellationToken callerToken)
    {
        try
        {
            await response.Content.LoadIntoBufferAsync(client.MaxResponseContentBufferSize, timeoutToken);
            return await TryReadAsync(response.Content, timeoutToken);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (OperationCanceledException) when (!callerToken.IsCancellationRequested)
        {
            return null;
        }
    }
}
