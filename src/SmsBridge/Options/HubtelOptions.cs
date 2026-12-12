namespace SmsBridge.Options;

/// <summary>Credentials and sender for Hubtel Quick Send SMS.</summary>
public sealed class HubtelOptions
{
    public required string ClientId { get; init; }
    public required string ClientSecret { get; init; }
    public required string From { get; init; }
    public string BaseUrl { get; init; } = "https://devp-sms03726-api.hubtel.com";
}
