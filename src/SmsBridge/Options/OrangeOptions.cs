namespace SmsBridge.Options;

/// <summary>OAuth client credentials and country sender for Orange SMS Africa and Middle East.</summary>
public sealed class OrangeOptions
{
    /// <summary>The application's client ID from the Orange Developer console.</summary>
    public required string ClientId { get; init; }
    /// <summary>The application's client secret.</summary>
    public required string ClientSecret { get; init; }
    /// <summary>The digits of the country sender number, such as 2250000 for Côte d'Ivoire.</summary>
    public required string SenderAddress { get; init; }
    /// <summary>An optional approved sender name of up to 11 letters, digits or spaces.</summary>
    public string? SenderName { get; init; }
}
