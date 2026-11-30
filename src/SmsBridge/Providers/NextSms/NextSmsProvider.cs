using System.Net.Http.Headers;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.NextSms;

internal sealed class NextSmsProvider(
    string name, NextSmsOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.NextSms;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        var recipient = message.To.TrimStart('+');
        using var request = JsonSmsSender.CreateRequest("https://messaging-service.co.tz/api/sms/v2/text/single", new
        {
            from = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From,
            to = recipient,
            text = message.Body
        });
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiToken);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.NextSms, request, Name, "NextSMS",
            (body, status) => MapResponse(body, status, recipient), cancellationToken);
    }

    private SmsSendResult? MapResponse(JsonElement body, int status, string recipient)
    {
        if (status is < 200 or >= 300)
            return null;

        var message = body.SingleItem("messages");
        if (message.Text("to")?.TrimStart('+') != recipient)
            return null;

        var id = message.Identifier("messageId");
        var messageStatus = message.Field("status");
        var code = messageStatus.Identifier("id");
        if (code is "53" or "54" or "55" or "56" or "59" or "60" or "61" or "62" or "63"
            or "64" or "65" or "66" or "67" or "68" or "69" or "107" or "110")
        {
            return SmsSendResult.Failed(Name, code, "NextSMS rejected the SMS submission.",
                mayHaveBeenAccepted: code is "64" or "65");
        }

        if (code is "74" or "75" or "76" or "79" or "80")
        {
            return new SmsSendResult
            {
                Provider = Name,
                ProviderMessageId = id,
                Status = SmsDeliveryStatus.Undelivered,
                ErrorCode = code,
                ErrorMessage = "NextSMS reported an SMS delivery failure.",
                MayHaveBeenAccepted = true
            };
        }

        return messageStatus.Text("groupName") switch
        {
            "PENDING" when id is not null => SmsSendResult.Succeeded(Name, id, SmsDeliveryStatus.Queued),
            "DELIVERED" when id is not null => SmsSendResult.Succeeded(Name, id, SmsDeliveryStatus.Delivered),
            "REJECTED" => SmsSendResult.Failed(Name, "REJECTED", "NextSMS rejected the recipient."),
            _ => null
        };
    }
}
