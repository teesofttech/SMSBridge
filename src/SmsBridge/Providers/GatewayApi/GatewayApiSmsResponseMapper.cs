using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.GatewayApi;

internal static class GatewayApiSmsResponseMapper
{
    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus, long recipient)
    {
        var id = body.Text("msg_id");
        // Treat IDs as opaque strings; their current ULID format is not guaranteed forever.
        if (string.IsNullOrWhiteSpace(id) || id.Any(char.IsControl))
            id = null;
        var actualRecipient = body.Field("recipient");
        var matches = actualRecipient.ValueKind == JsonValueKind.Number &&
            actualRecipient.TryGetInt64(out var actual) && actual == recipient;
        if (httpStatus == 202 && id is not null && matches)
            return SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted);

        var transient = httpStatus is 408 or 429 or >= 500;
        var code = httpStatus.ToString(CultureInfo.InvariantCulture);
        if (!transient && id is null && httpStatus is 400 or 401 or 403 or 404 or 422)
            return SmsSendResult.Failed(provider, code, "GatewayAPI rejected the message submission.");

        // Preserve ambiguity on unknown, malformed or contradictory acknowledgements.
        // Rate-limiting resubmission guarantees are not established by the reviewed contract.
        return new SmsSendResult
        {
            Provider = provider,
            ProviderMessageId = matches ? id : null,
            Status = SmsDeliveryStatus.Failed,
            ErrorCode = httpStatus is >= 200 and < 300 ? null : code,
            ErrorMessage = "GatewayAPI acceptance could not be confirmed.",
            IsTransientFailure = transient,
            MayHaveBeenAccepted = true
        };
    }
}
