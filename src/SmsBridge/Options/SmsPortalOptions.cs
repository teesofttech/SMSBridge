namespace SmsBridge.Options;

/// <summary>Configuration for SMSPortal REST v3 outbound SMS.</summary>
public sealed class SmsPortalOptions
{
    public required string ClientId { get; init; }
    public required string ApiSecret { get; init; }
    public required string From { get; init; }
}
