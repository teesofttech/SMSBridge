namespace SmsBridge.Options;

/// <summary>Configuration for Voicebip outbound SMS.</summary>
public sealed class VoicebipOptions
{
    public required string ApiKey { get; init; }
    public required string AgentId { get; init; }
    public required string From { get; init; }
}
