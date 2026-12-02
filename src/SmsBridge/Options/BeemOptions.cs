namespace SmsBridge.Options;

/// <summary>Configuration for Beem outbound SMS.</summary>
public sealed class BeemOptions
{
    public required string ApiKey { get; init; }
    public required string SecretKey { get; init; }
    public required string SenderId { get; init; }
}
