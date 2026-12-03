namespace SmsBridge.Options;

/// <summary>Configuration for mNotify BMS v2 quick SMS.</summary>
public sealed class MNotifyOptions
{
    public required string ApiKey { get; init; }
    public required string Sender { get; init; }
}
