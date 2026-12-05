namespace SmsBridge.Options;

/// <summary>Configuration for Semaphore outbound SMS.</summary>
public sealed class SemaphoreOptions
{
    public required string ApiKey { get; init; }

    /// <summary>
    /// Optional approved sender name. When omitted Semaphore applies the account's default
    /// registered sender name.
    /// </summary>
    public string? SenderName { get; init; }
}
