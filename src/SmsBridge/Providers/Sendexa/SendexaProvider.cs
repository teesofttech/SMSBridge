using System.Net.Http.Headers;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Sendexa;

internal sealed class SendexaProvider(
    string name, SendexaOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Sendexa;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        using var request = JsonSmsSender.CreateRequest("https://api.sendexa.co/v1/sms/send", new
        {
            to = message.To,
            from = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From,
            message = message.Body
        });
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", options.AuthToken);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Sendexa, request, Name, "Sendexa",
            MapResponse, cancellationToken);
    }

    private SmsSendResult? MapResponse(JsonElement body, int status)
    {
        var success = body.Field("success").ValueKind;
        var code = body.Text("code");
        if (status is >= 200 and < 300 && success == JsonValueKind.True &&
            code == "SMS_SENT" && body.Field("data").Identifier("messageId") is { } id)
            return SmsSendResult.Succeeded(Name, id);

        if (success != JsonValueKind.False && status is >= 200 and < 300)
            return null;

        if (code is "INVALID_CREDENTIALS" or "MISSING_AUTH_HEADER" or "EXPIRED_TOKEN" or "INSUFFICIENT_PERMISSIONS"
            or "VALIDATION_ERROR" or "MISSING_REQUIRED_FIELD" or "INVALID_PHONE_NUMBER" or "MESSAGE_TOO_LONG"
            or "MESSAGE_FAILED" or "UNSUPPORTED_COUNTRY" or "SENDER_ID_NOT_APPROVED" or "INSUFFICIENT_BALANCE"
            or "RATE_LIMIT_EXCEEDED" or "INTERNAL_ERROR" or "SERVICE_UNAVAILABLE")
        {
            var ambiguous = status == 408 || status >= 500 ||
                code is "MESSAGE_FAILED" or "INTERNAL_ERROR" or "SERVICE_UNAVAILABLE";
            return SmsSendResult.Failed(Name, code, "Sendexa reported an SMS failure.",
                isTransient: status == 429 || status >= 500 || status == 408,
                mayHaveBeenAccepted: ambiguous);
        }

        return null;
    }
}
