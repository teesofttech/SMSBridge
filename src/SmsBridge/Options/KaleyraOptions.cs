namespace SmsBridge.Options;

/// <summary>Kaleyra account pod.</summary>
public enum KaleyraRegion { India, Singapore, Europe, NorthAmerica }

/// <summary>Settings for Kaleyra's regional v1 SMS endpoint.</summary>
public sealed class KaleyraOptions
{
    public required string Sid { get; init; }
    public required string ApiKey { get; init; }
    public required string From { get; init; }
    public required KaleyraRegion Region { get; init; }
    public required string MessageType { get; init; }
    public required string CallbackProfileId { get; init; }
    public string? TemplateId { get; init; }
}
