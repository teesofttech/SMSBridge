namespace SmsBridge.Options;

/// <summary>Configuration for Textbelt outbound SMS.</summary>
public sealed class TextbeltOptions
{
    public required string ApiKey { get; init; }

    /// <summary>Optional business identification; not necessarily the displayed sender.</summary>
    public string? Sender { get; init; }
}
