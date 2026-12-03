using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.BulkSms;

internal static class BulkSmsSmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int status, string recipient)
    {
        if (status == 429)
            return SmsSendResult.Failed(provider, "429", "BulkSMS rate limited the request.", isTransient: true, mayHaveBeenAccepted: true);
        if (status == 201 && body.ValueKind == JsonValueKind.Array && body.GetArrayLength() == 1)
        {
            var item = body[0];
            var id = item.Text("id");
            if (!string.IsNullOrWhiteSpace(id) && !id.Any(char.IsControl) && item.Text("to") == recipient &&
                item.Field("status").Text("type") == "ACCEPTED")
                return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
            // Any record may already exist, even if its status is FAILED or unknown.
            return null;
        }
        if (status is >= 400 and < 500 && status != 408)
            return SmsSendResult.Failed(provider, status.ToString(CultureInfo.InvariantCulture), "BulkSMS rejected the request.");
        return null;
    }
}
