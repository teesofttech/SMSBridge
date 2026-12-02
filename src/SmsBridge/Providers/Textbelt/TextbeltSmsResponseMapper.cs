using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Textbelt;

internal static class TextbeltSmsResponseMapper
{
    internal static SmsSendResult? Map(string provider, JsonElement body, int status)
    {
        // Keep the shared HTTP transport classifications, including ambiguous 5xx and 408.
        if (status is 408 or 429 or >= 500)
            return null;

        var success = body.Field("success");
        var id = body.Identifier("textId");
        var error = body.Text("error");

        if (success.ValueKind == JsonValueKind.True && status is >= 200 and < 300 &&
            id is not null && body.Field("error").ValueKind == JsonValueKind.Undefined)
            return SmsSendResult.Succeeded(provider, id);

        if (success.ValueKind == JsonValueKind.False &&
            body.Field("textId").ValueKind == JsonValueKind.Undefined &&
            !string.IsNullOrWhiteSpace(error))
        {
            // Raw vendor errors are untrusted and may contain message data or credentials.
            // Recognise the documented examples; do not claim a vendor error-code contract.
            var (code, description) = error switch
            {
                "Out of quota" => ("out_of_quota", "Textbelt quota is exhausted."),
                "Incomplete request" => ("incomplete_request", "Textbelt rejected an incomplete request."),
                _ => ("provider_rejected", "Textbelt reported an unsuccessful send.")
            };
            return SmsSendResult.Failed(provider, code, description);
        }

        // Unrecognised or contradictory successful HTTP responses may hide acceptance.
        return null;
    }
}
