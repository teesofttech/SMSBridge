namespace SmsBridge.Options;

/// <summary>Settings for the current GatewayAPI Mobile Messaging API.</summary>
public sealed class GatewayApiOptions
{
    public required string ApiToken { get; init; }
    public required string From { get; init; }
    /// <summary>Use messaging.gatewayapi.com or messaging.gatewayapi.eu to match the account.</summary>
    public string BaseUrl { get; init; } = "https://messaging.gatewayapi.com";
}
