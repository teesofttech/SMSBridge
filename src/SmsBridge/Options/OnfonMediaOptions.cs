namespace SmsBridge.Options;

/// <summary>Credentials and sender ID for the Onfon Media SMS API.</summary>
public sealed class OnfonMediaOptions
{
    /// <summary>The access key Onfon issues for the AccessKey header.</summary>
    public required string AccessKey { get; init; }
    /// <summary>The account's API key, sent in the request body.</summary>
    public required string ApiKey { get; init; }
    /// <summary>The account's client ID, sent in the request body.</summary>
    public required string ClientId { get; init; }
    /// <summary>The approved sender ID.</summary>
    public required string SenderId { get; init; }
}
