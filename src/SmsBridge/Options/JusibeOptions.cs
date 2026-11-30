namespace SmsBridge.Options;

/// <summary>Configuration for Jusibe outbound SMS.</summary>
public sealed class JusibeOptions
{
    public required string PublicKey { get; init; }
    public required string AccessToken { get; init; }
    public required string From { get; init; }
}
