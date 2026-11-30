using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.WinSms;

internal sealed class WinSmsProvider(
    string name, WinSmsOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.WinSms;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(message.From))
            return SmsSendResult.Failed(Name, "sender_unsupported", "WinSMS uses the account sender.");

        var recipient = message.To.TrimStart('+');
        using var request = JsonSmsSender.CreateRequest("https://api.winsms.co.za/api/rest/v1/sms/outgoing/send", new
        {
            message = message.Body,
            recipients = new[] { new { mobileNumber = recipient } },
            maxSegments = options.MaxSegments
        });
        request.Headers.TryAddWithoutValidation("Authorization", options.ApiKey);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.WinSms, request, Name, "WinSMS",
            (body, status) => MapResponse(body, status, recipient), cancellationToken);
    }

    private SmsSendResult? MapResponse(JsonElement body, int status, string recipient)
    {
        if (status is < 200 or >= 300)
            return null;

        var response = body.SingleItem("recipients");
        if (response.Text("mobileNumber")?.TrimStart('+') != recipient)
            return null;

        var accepted = response.Field("accepted").ValueKind;
        if (accepted == JsonValueKind.True && response.Identifier("apiMessageId") is { } id)
            return SmsSendResult.Succeeded(Name, id);

        if (accepted == JsonValueKind.False)
        {
            var code = response.Text("acceptError");
            if (code is not ("INSUFFICIENT CREDITS" or "ACCOUNTLOCKED" or "TRIALNOT2SELF" or "TOOLONG"
                or "BADDEST" or "OPTEDOUT" or "WASPADNC"))
                code = "recipient_rejected";

            return SmsSendResult.Failed(Name, code, "WinSMS rejected the recipient.");
        }

        return null;
    }
}
