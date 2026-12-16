namespace SmsBridge.Options;

/// <summary>Provisioned host, API key and sender ID for the Eudor Bulk SMS API v1.</summary>
public sealed class EudorOptions
{
    /// <summary>The HTTPS API host Eudor shares during integration, e.g. https://api.example.com.</summary>
    public required string BaseUrl { get; init; }
    /// <summary>The API key issued during onboarding, without the Bearer prefix.</summary>
    public required string ApiKey { get; init; }
    /// <summary>An approved, pre-registered sender ID.</summary>
    public required string SenderId { get; init; }
}
