namespace SmsBridge.Options;

/// <summary>Product token and sender for CM.com Business Messaging SMS.</summary>
public sealed class CmComOptions
{
    public required string ProductToken { get; init; }
    public required string From { get; init; }
}
