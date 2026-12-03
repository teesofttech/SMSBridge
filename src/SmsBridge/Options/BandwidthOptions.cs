namespace SmsBridge.Options;

/// <summary>Configuration for Bandwidth Messaging V2 outbound SMS.</summary>
public sealed class BandwidthOptions
{
    public required string AccountId { get; init; }
    public required string ClientId { get; init; }
    public required string ClientSecret { get; init; }
    public required string ApplicationId { get; init; }
    public required string From { get; init; }
}
