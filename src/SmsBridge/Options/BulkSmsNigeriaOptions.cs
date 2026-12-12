namespace SmsBridge.Options;

/// <summary>Credentials, sender and routing for the BulkSMSNigeria API v2.</summary>
public sealed class BulkSmsNigeriaOptions
{
    public required string ApiToken { get; init; }
    /// <summary>Approved sender ID of at most 11 characters.</summary>
    public required string From { get; init; }
    /// <summary>Optional route: direct-refund (provider default), international, corporate, direct-corporate or otp.</summary>
    public string? Gateway { get; init; }
    /// <summary>Optional HTTPS delivery-report webhook sent as <c>callback_url</c>.</summary>
    public string? CallbackUrl { get; init; }
    /// <summary>Send to the sandbox, which simulates messages without delivering or charging.</summary>
    public bool UseSandbox { get; init; }
}
