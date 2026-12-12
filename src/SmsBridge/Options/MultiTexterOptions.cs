namespace SmsBridge.Options;

/// <summary>Account credentials and sender for the MultiTexter v2 SMS API.</summary>
public sealed class MultiTexterOptions
{
    public required string Email { get; init; }
    public required string Password { get; init; }
    /// <summary>Sender name recipients see, at most 11 characters.</summary>
    public required string SenderName { get; init; }
    /// <summary>When true, sends <c>forcednd=1</c> to deliver to DND-registered numbers.</summary>
    public bool ForceDndDelivery { get; init; }
}
