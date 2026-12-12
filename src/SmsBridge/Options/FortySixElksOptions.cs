namespace SmsBridge.Options;

/// <summary>Credentials, sender and optional delivery-report URL for the 46elks SMS API.</summary>
public sealed class FortySixElksOptions
{
    public required string ApiUsername { get; init; }
    public required string ApiPassword { get; init; }
    /// <summary>An alphanumeric sender ID (letter first, at most 11 characters) or an E.164 number.</summary>
    public required string From { get; init; }
    /// <summary>Optional absolute URL sent as <c>whendelivered</c> to receive delivery reports.</summary>
    public string? CallbackUrl { get; init; }
}
