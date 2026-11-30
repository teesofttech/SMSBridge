namespace SmsBridge.Options;

public enum MesajMessageType
{
    Transactional,
    Promotional
}

/// <summary>Configuration for Mesaj outbound SMS.</summary>
public sealed class MesajOptions
{
    public required string ApiKey { get; init; }
    public required string From { get; init; }
    public required MesajMessageType MessageType { get; init; }
}
