namespace SmsBridge.Options;

/// <summary>Configuration for KudiSMS corporate SMS.</summary>
public sealed class KudiSmsOptions
{
    public required string ApiKey { get; init; }
    public required string From { get; init; }
}
