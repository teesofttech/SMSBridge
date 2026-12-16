namespace SmsBridge.Options;

/// <summary>API key, sender ID and route for the Sendozi SMS API.</summary>
public sealed class SendoziOptions
{
    /// <summary>An API key with the messages:send scope (sk_test_… or sk_live_…), without the Bearer prefix.</summary>
    public required string ApiKey { get; init; }
    /// <summary>The approved sender ID, spelt exactly as approved, up to 11 characters.</summary>
    public required string Sender { get; init; }
    /// <summary>The required route: transactional or promotional.</summary>
    public required string Route { get; init; }
}
