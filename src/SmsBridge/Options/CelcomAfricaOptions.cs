namespace SmsBridge.Options;

/// <summary>Configuration for Celcom Africa outbound SMS.</summary>
public sealed class CelcomAfricaOptions
{
    public required string ApiKey { get; init; }
    public required string PartnerId { get; init; }
    public required string From { get; init; }
}
