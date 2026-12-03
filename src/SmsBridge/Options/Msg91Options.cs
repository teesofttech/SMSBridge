namespace SmsBridge.Options;

/// <summary>
/// MSG91 template SMS configuration. Requires a preconfigured SMS template and
/// applicable DLT approval. Body is one explicitly named template variable,
/// not arbitrary final SMS text. The template determines sender and fixed text.
/// </summary>
public sealed class Msg91Options
{
    public required string AuthKey { get; init; }
    public required string TemplateId { get; init; }
    /// <summary>The case-sensitive template variable populated from SmsMessage.Body.</summary>
    public required string BodyVariable { get; init; }
}
