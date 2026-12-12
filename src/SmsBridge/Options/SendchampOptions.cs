namespace SmsBridge.Options;

/// <summary>API key, sender and route for the Sendchamp SMS API.</summary>
public sealed class SendchampOptions
{
    /// <summary>Public/Access key from Account Settings &gt; API Keys &amp; Webhooks, without the Bearer prefix.</summary>
    public required string ApiKey { get; init; }
    /// <summary>A sender ID approved on the dashboard, or "Sendchamp".</summary>
    public required string Sender { get; init; }
    /// <summary>Required route: dnd, non_dnd or international.</summary>
    public string Route { get; init; } = "non_dnd";
}
