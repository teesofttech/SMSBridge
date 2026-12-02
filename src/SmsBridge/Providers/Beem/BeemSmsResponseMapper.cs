using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Beem;

internal static class BeemSmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int status)
    {
        var code = ReadNumber(body.Field("code"));
        if (code == 103)
            return SmsSendResult.Failed(provider, "103", "Beem reported a timeout or internal error.",
                isTransient: true, mayHaveBeenAccepted: true);

        // Keep the HTTP transport classification for server errors, timeouts and rate limits.
        if (status is 408 or 429 or >= 500)
            return null;

        var successful = body.Field("successful").ValueKind;
        var valid = ReadNumber(body.Field("valid"));
        var duplicates = ReadOptionalCount(body, "duplicates");

        if (status is >= 200 and < 300 && valid == 0 && duplicates == 1)
            return SmsSendResult.Failed(provider, "duplicate_recipient", "Beem reported a duplicate recipient.",
                mayHaveBeenAccepted: true);

        if (code is 101 or 102 or 104 or >= 109 and <= 123 && successful != JsonValueKind.True && valid is null or 0)
            return SmsSendResult.Failed(provider, code.Value.ToString(CultureInfo.InvariantCulture),
                "Beem rejected the SMS request.");

        if (status is < 200 or >= 300)
            return null;

        var invalid = ReadOptionalCount(body, "invalid");
        var optedOut = ReadOptionalCount(body, "opted_out");
        if (valid == 0 && duplicates == 0 && (invalid == 1 && optedOut == 0 || invalid == 0 && optedOut == 1))
            return SmsSendResult.Failed(provider, optedOut == 1 ? "recipient_opted_out" : "invalid_recipient",
                "Beem rejected the SMS recipient.");

        var id = body.Identifier("request_id");
        var total = body.Field("total_validated");
        return code == 100 && successful == JsonValueKind.True && id is not null &&
            valid == 1 && invalid == 0 && duplicates == 0 && optedOut == 0 &&
            (total.ValueKind == JsonValueKind.Undefined || ReadNumber(total) == 1)
            ? SmsSendResult.Succeeded(provider, id)
            : null;
    }

    private static int? ReadOptionalCount(JsonElement body, string name)
    {
        var value = body.Field(name);
        return value.ValueKind == JsonValueKind.Undefined ? 0 : ReadNumber(value);
    }

    private static int? ReadNumber(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;
}
