using System.Net.Http.Headers;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.EsmsAfrica;

internal sealed class EsmsAfricaProvider(
    string name, EsmsAfricaOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.EsmsAfrica;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, string> { ["to"] = message.To, ["text"] = message.Body };
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (!string.IsNullOrWhiteSpace(sender))
            payload["sender_id"] = sender;

        using var request = JsonSmsSender.CreateRequest("https://sms.esmsafrica.io/api/messages/send", payload);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.EsmsAfrica, request, Name, "eSMS Africa",
            MapResponse, cancellationToken);
    }

    private SmsSendResult? MapResponse(JsonElement body, int status)
    {
        if (status is >= 200 and < 300)
        {
            var id = body.Identifier("id");
            return body.Text("status") switch
            {
                "submitted" when id is not null => SmsSendResult.Succeeded(Name, id),
                "queued" when id is not null => SmsSendResult.Succeeded(Name, id, SmsDeliveryStatus.Queued),
                "failed" => new SmsSendResult
                {
                    Provider = Name,
                    ProviderMessageId = id,
                    Status = SmsDeliveryStatus.Failed,
                    ErrorCode = "gateway_rejected",
                    ErrorMessage = "eSMS Africa's gateway rejected the SMS."
                },
                _ => null
            };
        }

        if (status == 409)
            return SmsSendResult.Failed(Name, "409", "eSMS Africa reported a duplicate message.", mayHaveBeenAccepted: true);

        if (status == 403 && body.Field("error").Text("code") is
            ("recipient_opted_out" or "sender_not_approved" or "sender_id_required") and var code)
            return SmsSendResult.Failed(Name, code, "eSMS Africa refused the SMS request.");

        return null;
    }
}
