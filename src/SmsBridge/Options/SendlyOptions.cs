namespace SmsBridge.Options;

/// <summary>Configuration for Sendly (Nigeria) outbound SMS.</summary>
public sealed class SendlyOptions
{
    /// <summary>The API key sent as a Bearer token, in the form <c>publicKey.secret</c>.</summary>
    public required string ApiKey { get; init; }

    /// <summary>Approved sender ID used when <c>SmsMessage.From</c> is not set.</summary>
    public required string SenderId { get; init; }

    /// <summary>Sendly route, such as <c>TRANSACTIONAL</c>.</summary>
    public required string Route { get; init; }
}
