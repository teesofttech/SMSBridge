using System.Text.Json;

namespace SmsBridge.Internal.Http;

internal static class SmsJsonFields
{
    internal static JsonElement Field(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            ? value
            : default;

    internal static string? Text(this JsonElement element, string name)
    {
        var value = element.Field(name);
        return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    internal static string? Identifier(this JsonElement element, string name)
    {
        var value = element.Field(name);
        // Reading the original integer token preserves IDs beyond JavaScript's safe integer range.
        if (value.ValueKind == JsonValueKind.Number)
        {
            var digits = value.GetRawText();
            return digits.All(char.IsAsciiDigit) ? digits : null;
        }

        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    internal static JsonElement SingleItem(this JsonElement element, string name)
    {
        var value = element.Field(name);
        return value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 1 ? value[0] : default;
    }
}
