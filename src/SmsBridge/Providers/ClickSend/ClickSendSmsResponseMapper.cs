using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.ClickSend;

internal static class ClickSendSmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int status, string recipient)
    {
        if (status == 429)
            return SmsSendResult.Failed(provider, "429", "ClickSend rate limited the request.", isTransient: true, mayHaveBeenAccepted: true);
        if (status != 200) return null;
        var messages = body.Field("data").Field("messages");
        if (messages.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null or JsonValueKind.Array) ||
            (messages.ValueKind == JsonValueKind.Array && messages.GetArrayLength() > 1)) return null;
        var item = body.Field("data").SingleItem("messages");
        var idField = item.Field("message_id");
        if (idField.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null or JsonValueKind.String)) return null;
        var id = item.Text("message_id");
        var itemStatus = item.Text("status");
        var code = body.Text("response_code");
        if (code == "SUCCESS" && itemStatus == "SUCCESS" && item.Text("to") == recipient &&
            !string.IsNullOrWhiteSpace(id) && id.All(c => !char.IsControl(c)))
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
        // Contradictory IDs or acceptance markers cannot establish safe resubmission.
        if (idField.ValueKind == JsonValueKind.String || itemStatus == "SUCCESS") return null;
        var failure = code == "SUCCESS" && item.Text("to") == recipient ? itemStatus : code;
        return failure switch
        {
            "INVALID_RECIPIENT" or "INVALID_SENDER_ID" or "INSUFFICIENT_CREDIT" or "MISSING_CREDENTIALS" or
            "INVALID_CREDENTIALS" or "ACCOUNT_NOT_ACTIVATED" or "COUNTRY_NOT_ENABLED" =>
                SmsSendResult.Failed(provider, failure, "ClickSend rejected the SMS submission."),
            // A duplicate throttle does not prove that an earlier identical message was not sent.
            "THROTTLED" => SmsSendResult.Failed(provider, failure, "ClickSend throttled the SMS submission.",
                isTransient: true, mayHaveBeenAccepted: true),
            _ => null
        };
    }
}
