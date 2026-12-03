using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.MNotify;

internal static class MNotifySmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int httpStatus, string recipient)
    {
        var summary = body.Field("summary");
        var id = CampaignReference(summary);
        var status = body.Text("status");
        var code = body.Identifier("code");

        // mNotify's acceptance semantics for rate limiting are not established.
        // Do not fail over automatically on 429, timeouts or server failures.
        if (httpStatus is 408 or 429 or >= 500)
            return Ambiguous(provider, id, httpStatus.ToString(CultureInfo.InvariantCulture),
                $"mNotify returned HTTP {httpStatus}. Acceptance could not be confirmed.", transient: true);

        if (httpStatus is < 200 or >= 300)
        {
            // Contradictory evidence of a submitted campaign must not be discarded.
            if (id is not null || status == "success" || code == "2000")
                return Ambiguous(provider, id, httpStatus.ToString(CultureInfo.InvariantCulture),
                    "mNotify returned contradictory HTTP and submission results.");

            // These are HTTP classifications, not claims about vendor-specific error codes.
            return httpStatus switch
            {
                400 => SmsSendResult.Failed(provider, "400", "mNotify rejected the request."),
                401 => SmsSendResult.Failed(provider, "401", "mNotify rejected the authentication credentials."),
                403 => SmsSendResult.Failed(provider, "403", "mNotify denied the request."),
                422 => SmsSendResult.Failed(provider, "422", "mNotify could not process the request."),
                _ => null
            };
        }

        // An explicit error envelope without a campaign or conflicting success evidence is
        // a rejection, not a malformed success. Unknown codes are never assumed retryable.
        // Only retain short numeric codes; raw vendor messages may contain sensitive data.
        if (status == "error" && code != "2000" &&
            summary.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return SmsSendResult.Failed(provider, SafeErrorCode(code) ?? "provider_rejected",
                "mNotify reported an unsuccessful submission.");

        if (status != "success" || code != "2000")
            return Ambiguous(provider, id, null, "mNotify returned an unexpected submission response.");

        var sent = Count(summary.Field("total_sent"));
        var rejected = Count(summary.Field("total_rejected"));
        var contacts = Count(summary.Field("contacts"));
        var droppedField = summary.Field("international_dropped");
        var dropped = droppedField.ValueKind == JsonValueKind.Undefined ? 0 : Count(droppedField);
        var numbers = summary.Field("numbers_sent");

        // An acknowledged campaign can contain no accepted recipient. Conflicting counts
        // are ambiguous; do not assume whether rejection and dropped counts overlap.
        if (sent == 0 && contacts is 0 or 1 &&
            ((rejected == 1 && dropped == 0) || (rejected == 0 && dropped == 1)) &&
            (numbers.ValueKind == JsonValueKind.Undefined ||
             numbers.ValueKind == JsonValueKind.Array && numbers.GetArrayLength() == 0))
            return SmsSendResult.Failed(provider, dropped == 1 ? "international_dropped" : "recipient_rejected",
                "mNotify did not accept the recipient.");

        if (sent == 1 && contacts == 1 && rejected == 0 && dropped == 0 && id is not null &&
            (numbers.ValueKind == JsonValueKind.Undefined ||
             numbers.ValueKind == JsonValueKind.Array && numbers.GetArrayLength() == 1 &&
             MatchesRecipient(numbers[0], recipient)))
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);

        // Keep a valid campaign reference for reconciliation, without asserting acceptance.
        return Ambiguous(provider, id, null, "mNotify returned incomplete or contradictory submission results.");
    }

    private static SmsSendResult Ambiguous(string provider, string? id, string? code, string message,
        bool transient = false) => new()
    {
        Success = false,
        Provider = provider,
        ProviderMessageId = id,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = message,
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };

    private static string? SafeErrorCode(string? code) =>
        code is { Length: 4 } && code.All(char.IsAsciiDigit) ? code : null;

    private static string? CampaignReference(JsonElement summary)
    {
        var id = summary.Identifier("_id");
        // Treat the reference as an opaque token, not arbitrary provider text.
        return id is { Length: <= 128 } &&
            id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? id : null;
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
