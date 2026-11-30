namespace SmsBridge.Options;

/// <summary>Configuration for XCall outbound SMS.</summary>
public sealed class XCallOptions
{
    /// <summary>The token generated in XCall API Credentials, without the Basic prefix.</summary>
    public required string AuthToken { get; init; }

    public required string From { get; init; }
}
