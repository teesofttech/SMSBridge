namespace SmsBridge.Options;

/// <summary>Credentials and traffic type for the Telesign SMS API.</summary>
public sealed class TelesignOptions
{
    public required string CustomerId { get; init; }
    public required string ApiKey { get; init; }
    /// <summary>Traffic type: ARN (alerts, reminders, notifications), OTP or MKT.</summary>
    public string MessageType { get; init; } = "ARN";
}
