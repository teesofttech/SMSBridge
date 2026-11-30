using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.CelcomAfrica;

internal sealed class CelcomAfricaProvider(
    string name, CelcomAfricaOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.CelcomAfrica;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        using var request = JsonSmsSender.CreateRequest("https://isms.celcomafrica.com/api/services/sendsms/", new
        {
            apikey = options.ApiKey,
            partnerID = options.PartnerId,
            mobile = message.To.TrimStart('+'),
            message = message.Body,
            shortcode = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From
        });
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.CelcomAfrica, request, Name, "Celcom Africa",
            MapResponse, cancellationToken);
    }

    private SmsSendResult? MapResponse(JsonElement body, int status)
    {
        if (status is < 200 or >= 300)
            return null;

        var response = body.SingleItem("responses");
        var value = response.Identifier("respose-code") ?? response.Identifier("response-code");
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var code))
            return null;

        if (code == 200)
        {
            var id = response.Identifier("messageid");
            return id is not null ? SmsSendResult.Succeeded(Name, id) : null;
        }

        var ambiguous = code is not (1001 or 1002 or 1003 or 1004 or 1006 or 1009 or 1010);
        return SmsSendResult.Failed(Name, code.ToString(CultureInfo.InvariantCulture),
            "Celcom Africa reported an SMS failure.", isTransient: code == 4090, mayHaveBeenAccepted: ambiguous);
    }
}
