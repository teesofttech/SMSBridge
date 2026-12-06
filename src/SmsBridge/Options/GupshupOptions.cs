namespace SmsBridge.Options;

/// <summary>Configuration for Gupshup Enterprise SMS outbound SMS.</summary>
public sealed class GupshupOptions
{
    /// <summary>The Gupshup Enterprise account user ID.</summary>
    public required string UserId { get; init; }

    /// <summary>The Gupshup Enterprise account password.</summary>
    public required string Password { get; init; }

    /// <summary>The approved sender ID (mask) used when <c>SmsMessage.From</c> is not set.</summary>
    public required string From { get; init; }
}
