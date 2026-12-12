namespace SmsBridge.Internal.Text;

/// <summary>GSM 03.38 default alphabet detection (basic set plus extension table).</summary>
internal static class Gsm7
{
    private const string BasicCharacters =
        "@£$¥èéùìòÇ\nØø\rÅåΔ_ΦΓΛΩΠΨΣΘΞ ÆæßÉ !\"#¤%&'()*+,-./0123456789:;<=>?¡ABCDEFGHIJKLMNOPQRSTUVWXYZÄÖÑÜ§¿abcdefghijklmnopqrstuvwxyzäöñüà";

    private const string ExtensionCharacters = "^{}\\[~]|€";

    /// <summary>True when every character can be sent with GSM-7 encoding.</summary>
    internal static bool IsEncodable(string value) =>
        value.All(character => BasicCharacters.Contains(character) || ExtensionCharacters.Contains(character));
}
