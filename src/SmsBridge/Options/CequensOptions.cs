namespace SmsBridge.Options;

/// <summary>Configuration for the CEQUENS SMS API. Supply an existing bearer access token.</summary>
public sealed class CequensOptions
{
    public required string ApiToken { get; init; }
    public required string From { get; init; }
}
