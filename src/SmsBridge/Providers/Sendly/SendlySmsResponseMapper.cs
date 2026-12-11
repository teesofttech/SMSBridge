using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Sendly;

internal static class SendlySmsResponseMapper
{
    internal static SmsSendResult FromResponse(string providerName, string? body)
    {
        if (body is not null)
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;

                // Sendly reports rejections (unapproved sender, opt-out, balance, validation) as an error object.
                var error = root.Field("error");
                if (error.ValueKind == JsonValueKind.Object)
                {
                    return SmsSendResult.Failed(providerName, SafeCode(error.Text("code")) ?? "send_failed",
                        "Sendly rejected the message.");
                }

                var data = root.Field("data");
                var status = data.Text("status");
                if (status is not null && IsRejection(status))
                {
                    return SmsSendResult.Failed(providerName, status.ToLowerInvariant(),
                        "Sendly rejected the message.");
                }

                if (data.Identifier("messageId") is { } id)
                    return SmsSendResult.Succeeded(providerName, id, MapStatus(status));
            }
            catch (JsonException)
            {
                // An unreadable acknowledgement can still follow an accepted send.
            }
        }

        return ProviderResponseFailures.InvalidSuccessResponse(providerName, "Sendly");
    }

    internal static SmsSendResult FromHttpError(string providerName, int status, string? body)
    {
        var ambiguous = status == 408 || status >= 500;
        return SmsSendResult.Failed(providerName,
            ReadErrorCode(body) ?? status.ToString(CultureInfo.InvariantCulture),
            $"Sendly returned HTTP {status}.", isTransient: ambiguous || status == 429,
            mayHaveBeenAccepted: ambiguous);
    }

    private static string? ReadErrorCode(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;
        try
        {
            using var document = JsonDocument.Parse(body);
            return SafeCode(document.RootElement.Field("error").Text("code"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Only code-shaped values reach diagnostics; provider messages can quote recipients or content.
    private static string? SafeCode(string? code) =>
        code is { Length: > 0 and <= 64 } && char.IsAsciiLetterUpper(code[0]) &&
        code.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_')
            ? code
            : null;

    private static bool IsRejection(string status) =>
        status.Equals("FAILED", StringComparison.OrdinalIgnoreCase) ||
        status.Equals("REJECTED", StringComparison.OrdinalIgnoreCase);

    private static SmsDeliveryStatus MapStatus(string? status) => status?.ToUpperInvariant() switch
    {
        "QUEUED" => SmsDeliveryStatus.Queued,
        "SENT" => SmsDeliveryStatus.Sent,
        // SUBMITTED (documented) and any later status mean acceptance, not delivery.
        _ => SmsDeliveryStatus.Accepted
    };
}
