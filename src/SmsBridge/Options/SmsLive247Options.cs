namespace SmsBridge.Options;

/// <summary>API key and sender ID for the SMSLive247 v5 API.</summary>
public sealed class SmsLive247Options
{
    /// <summary>The Developer API Key from My Account &gt; Account Details, without the Bearer prefix.</summary>
    public required string ApiKey { get; init; }
    /// <summary>The sender ID shown to recipients.</summary>
    public required string SenderId { get; init; }
}
