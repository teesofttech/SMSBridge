namespace SmsBridge.Options;

/// <summary>Configuration for WinSMS outbound SMS.</summary>
public sealed class WinSmsOptions
{
    public required string ApiKey { get; init; }
    public int MaxSegments { get; init; } = 1;
}
