namespace SmsBridge.Options;

/// <summary>Credentials and sender for the Advanta Africa SMS API.</summary>
public sealed class AdvantaOptions
{
    /// <summary>The account's API key (not an app key).</summary>
    public required string ApiKey { get; init; }
    /// <summary>The account's partner ID.</summary>
    public required string PartnerId { get; init; }
    /// <summary>The sender ID or shortcode assigned to the account; case-sensitive.</summary>
    public required string Shortcode { get; init; }
}
