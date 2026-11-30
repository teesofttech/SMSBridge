namespace SmsBridge.Options;

/// <summary>Configuration for Sendexa outbound SMS.</summary>
public sealed class SendexaOptions
{
    public required string AuthToken { get; init; }
    public required string From { get; init; }
}
