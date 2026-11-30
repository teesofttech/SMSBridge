namespace SmsBridge.Options;

/// <summary>Configuration for eSMS Africa outbound SMS.</summary>
public sealed class EsmsAfricaOptions
{
    public required string ApiKey { get; init; }
    public string? From { get; init; }
}
