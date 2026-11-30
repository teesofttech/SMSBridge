namespace SmsBridge.Options;

/// <summary>Configuration for NextSMS outbound SMS.</summary>
public sealed class NextSmsOptions
{
    public required string ApiToken { get; init; }
    public required string From { get; init; }
}
