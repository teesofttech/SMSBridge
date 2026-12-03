namespace SmsBridge.Options;

/// <summary>Settings for Route Mobile SGN JSON SMS.</summary>
public sealed class RouteMobileOptions
{
    public required string Username { get; init; }
    public required string Password { get; init; }
    public required string From { get; init; }
}
