namespace SmsBridge.Options;

/// <summary>Configuration for DIDWW outbound SMS.</summary>
public sealed class DidwwOptions
{
    public required string Username { get; init; }
    public required string Password { get; init; }
    public required string From { get; init; }
}
