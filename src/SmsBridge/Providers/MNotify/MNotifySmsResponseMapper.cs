using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.MNotify;

internal static class MNotifySmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int httpStatus, string recipient)
    {
        // Preserve shared HTTP classifications, especially uncertain 408/5xx responses.
        if (httpStatus is < 200 or >= 300)
            return null;

        if (body.Text("status") != "success" || body.Identifier("code") != "2000")
            return null;

        var summary = body.Field("summary");
        var sent = Count(summary.Field("total_sent"));
        var rejected = Count(summary.Field("total_rejected"));
        var contacts = Count(summary.Field("contacts"));
        var droppedField = summary.Field("international_dropped");
        var dropped = droppedField.ValueKind == JsonValueKind.Undefined ? 0 : Count(droppedField);
        var numbers = summary.Field("numbers_sent");

        // The API can acknowledge a campaign even when no recipient was accepted.
        // Never infer delivery from a campaign identifier alone.
        if (sent == 0 && contacts is 0 or 1 && rejected is 0 or 1 && dropped is 0 or 1 &&
            (rejected == 1 || dropped == 1) &&
            (numbers.ValueKind == JsonValueKind.Undefined ||
             numbers.ValueKind == JsonValueKind.Array && numbers.GetArrayLength() == 0))
            return SmsSendResult.Failed(provider, dropped == 1 ? "international_dropped" : "recipient_rejected",
                "mNotify did not accept the recipient.");

        var id = summary.Identifier("_id");
        if (sent == 1 && contacts == 1 && rejected == 0 && dropped == 0 && id is not null &&
            (numbers.ValueKind == JsonValueKind.Undefined ||
             numbers.ValueKind == JsonValueKind.Array && numbers.GetArrayLength() == 1 &&
             MatchesRecipient(numbers[0], recipient)))
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);

        // Missing or contradictory counters leave submission uncertain.
        return null;
    }

    private static bool MatchesRecipient(JsonElement value, string recipient)
    {
        var number = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
        if (string.IsNullOrWhiteSpace(number))
            return false;

        var expected = MNotifySmsRequestMapper.FormatRecipient(recipient);
        var actual = MNotifySmsRequestMapper.FormatRecipient(number);
        if (actual.TrimStart('+') == expected.TrimStart('+'))
            return true;
        // A JSON number can omit the leading zero of a Ghana national number.
        return value.ValueKind == JsonValueKind.Number &&
            expected.Length == 10 && expected[0] == '0' && actual == expected[1..];
    }

    private static int? Count(JsonElement field) =>
        field.ValueKind == JsonValueKind.Number && field.TryGetInt32(out var value) ? value : null;
}
