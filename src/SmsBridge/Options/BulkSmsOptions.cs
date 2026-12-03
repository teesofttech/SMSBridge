namespace SmsBridge.Options;

/// <summary>API token settings for the BulkSMS.com JSON API.</summary>
public sealed class BulkSmsOptions
{
    public required string TokenId { get; init; }
    public required string TokenSecret { get; init; }
    public string? From { get; init; }
}
