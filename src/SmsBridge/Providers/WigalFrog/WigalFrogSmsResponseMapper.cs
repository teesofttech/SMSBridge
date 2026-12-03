using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.WigalFrog;

internal static class WigalFrogSmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int httpStatus, string messageId)
    {
        var status = body.Text("status");
        // The documented server error is uncertain: do not automatically send again.
        if (status == "ERROR" && (httpStatus == 500 || httpStatus is >= 200 and < 300))
            return SmsSendResult.Failed(provider, "ERROR", "FROG reported a server error.",
                isTransient: true, mayHaveBeenAccepted: true);

        if (httpStatus is 408 or 429 or >= 500)
            return null;

        if (httpStatus == 200 && status == "ACCEPTD" &&
            body.Text("message") is { } description && !string.IsNullOrWhiteSpace(description))
            return SmsSendResult.Succeeded(provider, messageId, SmsDeliveryStatus.Queued);

        // Match documented HTTP/status pairs. Never log raw provider messages.
        return (httpStatus, status) switch
        {
            (400, "INVALID_REQUEST") => SmsSendResult.Failed(provider, "INVALID_REQUEST", "FROG rejected the request."),
            (401, "UNAUTHORIZED") => SmsSendResult.Failed(provider, "UNAUTHORIZED", "FROG rejected the credentials."),
            (403, "FORBIDDEN") => SmsSendResult.Failed(provider, "FORBIDDEN", "FROG denied the request."),
            (404, "SENDER_ID_NOT_FOUND") => SmsSendResult.Failed(provider, "SENDER_ID_NOT_FOUND", "FROG did not find the sender ID."),
            _ => null
        };
    }
}
