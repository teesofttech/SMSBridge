namespace SmsBridge.Options;

/// <summary>Token and sender for The SMS Works REST API.</summary>
public sealed class TheSmsWorksOptions
{
    /// <summary>The JSON Web Token exactly as generated in the account's API Key section (sent as the Authorization value).</summary>
    public required string JwtToken { get; init; }
    /// <summary>Alphanumeric sender of 3 to 11 letters/digits, or a numeric sender of up to 15 digits.</summary>
    public required string Sender { get; init; }
    /// <summary>Optional per-message delivery-report webhook sent as <c>deliveryreporturl</c>.</summary>
    public string? DeliveryReportUrl { get; init; }
}
