namespace SmsBridge.Options;

/// <summary>Configuration for Wigal FROG V3 outbound SMS.</summary>
public sealed class WigalFrogOptions
{
    public required string ApiKey { get; init; }
    public required string Username { get; init; }
    public required string SenderId { get; init; }
}
