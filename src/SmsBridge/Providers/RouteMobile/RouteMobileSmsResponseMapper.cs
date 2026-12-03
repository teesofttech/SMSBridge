using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.RouteMobile;

internal static class RouteMobileSmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int status, string recipient)
    {
        if (status == 429) return SmsSendResult.Failed(provider, "429", "Route Mobile rate limited the request.", isTransient: true, mayHaveBeenAccepted: true);
        var item = body.SingleItem("response");
        var id = item.Text("messageid");
        if (status == 200 && item.Text("mobileno") == recipient)
        {
            var code = item.Text("status");
            if (code == "1701" && !string.IsNullOrWhiteSpace(id) && !id.Any(char.IsControl))
                return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);
            // An ID alongside an error is contradictory: do not resubmit it elsewhere.
            if (!string.IsNullOrWhiteSpace(id)) return null;
            return code switch
            {
                "1702" or "1703" or "1704" or "1705" or "1706" or "1707" or "1708" or "1025" =>
                    SmsSendResult.Failed(provider, code, "Route Mobile rejected the request."),
                // Only 1709 is eligible for retry under the platform's stated policy.
                "1709" => SmsSendResult.Failed(provider, code, "Route Mobile user validation failed.", isTransient: true),
                "1710" or "1715" => SmsSendResult.Failed(provider, code, "Route Mobile could not confirm submission.", isTransient: true, mayHaveBeenAccepted: true),
                _ => null
            };
        }
        if (status is >= 400 and < 500 && status != 408)
            return SmsSendResult.Failed(provider, status.ToString(CultureInfo.InvariantCulture), "Route Mobile rejected the request.",
                mayHaveBeenAccepted: !string.IsNullOrWhiteSpace(id));
        return null;
    }
}
