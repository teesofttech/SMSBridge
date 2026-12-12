namespace SmsBridge.Options;

/// <summary>Space, project credentials and sender for the SignalWire Compatibility (LaML) REST API.</summary>
public sealed class SignalWireOptions
{
    /// <summary>The Space subdomain: "acme" for https://acme.signalwire.com.</summary>
    public required string SpaceName { get; init; }
    public required string ProjectId { get; init; }
    /// <summary>A project API token with the Messaging scope.</summary>
    public required string ApiToken { get; init; }
    /// <summary>A purchased SignalWire number in E.164 format.</summary>
    public required string From { get; init; }
    /// <summary>Optional URL sent as <c>StatusCallback</c> for message status changes.</summary>
    public string? StatusCallbackUrl { get; init; }
}
