using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.SmsBoosting;

/// <summary>
/// Maps the documented Jeecg envelope: { success, code, message, result }.
/// A send is accepted only when success is true and a query id is present in result.
/// </summary>
internal static class SmsBoostingSmsResponseMapper
{
    internal static SmsSendResult Map(string provider, int httpStatus, string? body)
    {
        if (body is not null)
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;
                var success = root.Field("success");
                if (success.ValueKind == JsonValueKind.False)
                {
                    return SmsSendResult.Failed(provider, EnvelopeCode(root), "SMSBoosting rejected the message.");
                }
                if (success.ValueKind == JsonValueKind.True && httpStatus is >= 200 and < 300)
                {
                    var result = root.Field("result");
                    var id = result.Identifier("id") ?? result.Identifier("messageId") ??
                             result.Identifier("msgId") ?? result.Identifier("queryId");
                    if (id is not null)
                        return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
                }
            }
            catch (JsonException)
            {
                // An unreadable acknowledgement can still follow an accepted send.
            }
        }

        if (httpStatus is >= 200 and < 300)
            return ProviderResponseFailures.InvalidSuccessResponse(provider, "SMSBoosting");

        var ambiguous = httpStatus == 408 || httpStatus >= 500;
        return SmsSendResult.Failed(provider, httpStatus.ToString(CultureInfo.InvariantCulture),
            $"SMSBoosting returned HTTP {httpStatus}.", isTransient: ambiguous || httpStatus == 429,
            mayHaveBeenAccepted: ambiguous);
    }

    private static string? EnvelopeCode(JsonElement root)
    {
        var code = root.Field("code");
        if (code.ValueKind == JsonValueKind.Number)
            return code.GetRawText();
        var text = root.Text("code");
        return text is { Length: > 0 and <= 64 } ? text : null;
    }
}
