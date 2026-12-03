namespace SmsBridge.Options;

/// <summary>Configuration for the D7 Networks SMS API. Supply an existing bearer access token.</summary>
public sealed class D7NetworksOptions
{
    public required string ApiToken { get; init; }
    public required string From { get; init; }
}
