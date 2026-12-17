using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Advanta;

internal sealed class AdvantaSmsProvider(string name, AdvantaOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Advanta;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!AdvantaSmsRequestMapper.TryRecipient(message.To, out var mobile))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Advanta requires one mobile number, such as 254700000000 or 0700000000.");
        var shortcode = string.IsNullOrWhiteSpace(message.From) ? options.Shortcode : message.From;
        if (!AdvantaSmsRequestMapper.ValidShortcode(shortcode))
            return SmsSendResult.Failed(Name, "invalid_sender", "Advanta requires the assigned sender ID or shortcode.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "Advanta requires message text.");

        using var request = AdvantaSmsRequestMapper.CreateRequest(message, options, shortcode, mobile);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.Advanta, request, Name, "Advanta",
            (body, status) => AdvantaSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
