namespace SmsBridge.Options;

/// <summary>API key and sender for the FireText sendsms API.</summary>
public sealed class FireTextOptions
{
    /// <summary>API key from Settings &gt; API in the FireText account.</summary>
    public required string ApiKey { get; init; }
    /// <summary>Sender of 3 to 11 letters or digits.</summary>
    public required string From { get; init; }
}
