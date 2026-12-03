namespace SmsBridge.Options;

/// <summary>Settings for the Taqnyat outbound SMS API.</summary>
public sealed class TaqnyatOptions
{
    public required string BearerToken { get; init; }
    public required string From { get; init; }
}
