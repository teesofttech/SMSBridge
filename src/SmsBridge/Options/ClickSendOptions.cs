namespace SmsBridge.Options;

/// <summary>Credentials and sender for ClickSend REST v3 immediate outbound SMS.</summary>
public sealed class ClickSendOptions
{
    public required string Username { get; init; }
    public required string ApiKey { get; init; }
    public required string From { get; init; }
}
