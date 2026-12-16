namespace SmsBridge.Internal;

/// <summary>GSM 03.38 default alphabet checks for providers that need an explicit Unicode flag.</summary>
internal static class Gsm7
{
    private const string BasicCharacters =
        "@£$¥èéùìòÇ\nØø\rÅåΔ_ΦΓΛΩΠΨΣΘΞ ÆæßÉ !\"#¤%&'()*+,-./0123456789:;<=>?¡ABCDEFGHIJKLMNOPQRSTUVWXYZÄÖÑÜ§¿abcdefghijklmnopqrstuvwxyzäöñüà";

    // Includes form feed (escape 0x0A).
    private const string ExtensionCharacters = "\f^{}\\[~]|€";

    /// <summary>True when every character is in the GSM-7 basic set or its extension table.</summary>
    internal static bool IsEncodable(string value) =>
        value.All(character => BasicCharacters.Contains(character) || ExtensionCharacters.Contains(character));
}
