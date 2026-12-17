namespace SmsBridge.Options;

/// <summary>API key, secret and sender ID for the SMSLeopard SMS API.</summary>
public sealed class SmsLeopardOptions
{
    /// <summary>The API key, used as the Basic auth user name.</summary>
    public required string ApiKey { get; init; }
    /// <summary>The API secret, used as the Basic auth password.</summary>
    public required string ApiSecret { get; init; }
    /// <summary>A sender ID assigned to the account (SMS_Leopard for testing).</summary>
    public required string Source { get; init; }
}
