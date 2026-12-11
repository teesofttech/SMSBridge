namespace SmsBridge.Options;

/// <summary>Configuration for Telerivet REST API outbound SMS.</summary>
public sealed class TelerivetOptions
{
    /// <summary>API key used as the Basic authentication username.</summary>
    public required string ApiKey { get; init; }

    /// <summary>ID of the Telerivet project that sends the message, such as <c>PJ2ad0100821a98bea</c>.</summary>
    public required string ProjectId { get; init; }

    /// <summary>
    /// Optional ID of the phone or route that sends the message. When omitted Telerivet uses the
    /// project's default sender route.
    /// </summary>
    public string? RouteId { get; init; }
}
