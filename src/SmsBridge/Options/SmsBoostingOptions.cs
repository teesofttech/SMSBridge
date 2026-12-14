namespace SmsBridge.Options;

/// <summary>Configuration for the SMSBoosting A2P SMS Boosting v1 API.</summary>
public sealed class SmsBoostingOptions
{
    /// <summary>Workspace interface key (type API), sent as a Bearer token.</summary>
    public required string ApiKey { get; init; }

    /// <summary>Default sender ID used when <c>SmsMessage.From</c> is not set.</summary>
    public required string From { get; init; }

    /// <summary>Optional message type selector forwarded as <c>smstype</c>.</summary>
    public string? SmsType { get; init; }

    /// <summary>API origin. Defaults to the public v1 endpoint.</summary>
    public required string BaseUrl { get; init; }
}
