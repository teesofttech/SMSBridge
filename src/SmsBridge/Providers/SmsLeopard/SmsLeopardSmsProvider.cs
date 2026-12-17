using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.SmsLeopard;

internal sealed class SmsLeopardSmsProvider(string name, SmsLeopardOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.SmsLeopard;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!SmsLeopardSmsRequestMapper.TryRecipient(message.To, out var number))
            return SmsSendResult.Failed(Name, "invalid_recipient", "SMSLeopard requires one mobile number with its country code, such as 254700000000.");
        var source = string.IsNullOrWhiteSpace(message.From) ? options.Source : message.From;
        if (!SmsLeopardSmsRequestMapper.ValidSource(source))
            return SmsSendResult.Failed(Name, "invalid_sender", "SMSLeopard requires a sender ID assigned to the account.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "SMSLeopard requires message text.");

        using var request = SmsLeopardSmsRequestMapper.CreateRequest(message, options, source, number);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.SmsLeopard, request, Name, "SMSLeopard",
            (body, status) => SmsLeopardSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
