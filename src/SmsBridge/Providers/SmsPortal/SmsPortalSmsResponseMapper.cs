using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.SmsPortal;

internal static class SmsPortalSmsResponseMapper
{
    internal static SmsSendResult FromResponse(string name, string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var status = root.Field("statusCode");
            var send = root.Field("sendResponse");
            var errors = root.Field("errors");
            var faults = send.Field("errorReport").Field("faults");
            var count = send.Field("messages");
            var accepted = count.ValueKind == JsonValueKind.Number && count.TryGetInt32(out var messages) && messages > 0;
            if ((status.ValueKind == JsonValueKind.Number && status.TryGetInt32(out var code) && code != 0) ||
                (errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0) ||
                (faults.ValueKind == JsonValueKind.Array && faults.GetArrayLength() > 0))
            {
                var errorCode = errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0
                    ? errors[0].Text("errorCode") : null;
                // Only documented codes may reach logs; provider text can contain recipient or message data.
                var safeCode = errorCode is "InvalidParameter.Format" or "InvalidParameter.Type" or
                    "RequiredParameter.Missing" or "InsufficientCredits" or "IncorrectScheduledDate" or
                    "DestinationAddress.NoNetworkFound" or "DestinationAddress.Invalid" or
                    "DestinationAddress.Optout" or "DuplicateMessage" or "EmptySend.NoValidMessages" or
                    "InternalServerError" ? errorCode : "send_rejected";
                var transient = safeCode == "InternalServerError";
                return SmsSendResult.Failed(name, safeCode, "SMSPortal reported send errors or message faults.",
                    isTransient: transient,
                    mayHaveBeenAccepted: transient || accepted || count.ValueKind != JsonValueKind.Number);
            }

            if (status.ValueKind == JsonValueKind.Number && status.TryGetInt32(out var success) && success == 0 &&
                errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() == 0 &&
                faults.ValueKind == JsonValueKind.Array && faults.GetArrayLength() == 0 &&
                count.ValueKind == JsonValueKind.Number && count.TryGetInt32(out var total) && total == 1 &&
                send.Identifier("eventId") is { } id && id.All(char.IsAsciiDigit) && id.Any(c => c != '0'))
                return SmsSendResult.Succeeded(name, id, SmsDeliveryStatus.Accepted);
        }
        catch (JsonException) { }
        return ProviderResponseFailures.InvalidSuccessResponse(name, "SMSPortal");
    }

    internal static SmsSendResult FromHttpError(string name, int status, bool authentication = false) =>
        SmsSendResult.Failed(name, (authentication ? "auth_" : "") + status.ToString(CultureInfo.InvariantCulture),
            authentication ? "SMSPortal authentication failed before SMS submission." : $"SMSPortal returned HTTP {status}.",
            isTransient: status is 408 or 429 or >= 500,
            mayHaveBeenAccepted: !authentication && (status is 408 or >= 500));
}
