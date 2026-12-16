namespace SmsBridge.Options;

/// <summary>Integration API key and optional sender for the Clickatell One API.</summary>
public sealed class ClickatellOptions
{
    /// <summary>The integration API key from the Clickatell portal, sent as the raw Authorization header value.</summary>
    public required string ApiKey { get; init; }
    /// <summary>Optional two-way number or sender ID. Required by Clickatell for two-way messaging in the USA.</summary>
    public string? From { get; init; }
}
