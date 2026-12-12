using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.FortySixElks;

internal sealed class FortySixElksSmsProvider(string name, FortySixElksOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.FortySixElks;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!FortySixElksSmsRequestMapper.ValidE164(message.To))
            return SmsSendResult.Failed(Name, "invalid_recipient", "46elks requires one recipient in E.164 format.");
        var sender = string.IsNullOrWhiteSpace(message.From) ? options.From : message.From;
        if (!FortySixElksSmsRequestMapper.ValidSender(sender))
            return SmsSendResult.Failed(Name, "invalid_sender",
                "46elks requires an alphanumeric sender of at most 11 characters starting with a letter, or an E.164 number.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "46elks requires message text.");

        using var request = FortySixElksSmsRequestMapper.CreateRequest(message, options, sender);
        return await JsonSmsSender.SendAsync(factory, HttpClientNames.FortySixElks, request, Name, "46elks",
            (body, status) => FortySixElksSmsResponseMapper.Map(Name, body, status), cancellationToken);
    }
}
