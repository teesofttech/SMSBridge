using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.Orange;

internal sealed class OrangeSmsProvider(string name, OrangeOptions options, IHttpClientFactory factory,
    TimeProvider? timeProvider = null) : ISmsProvider, IDisposable
{
    // Orange documents expires_in both as a number and as a string ("3600").
    private static readonly ClientCredentialsEndpoint OAuth = new(
        "Orange", HttpClientNames.OrangeOAuth, OrangeSmsRequestMapper.TokenUrl, AcceptStringExpiry: true);
    private readonly ClientCredentialsTokenProvider _tokens = new(name, OAuth, options.ClientId, options.ClientSecret,
        factory, timeProvider ?? TimeProvider.System);
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.Orange;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OrangeSmsRequestMapper.TryRecipient(message.To, out var address))
            return SmsSendResult.Failed(Name, "invalid_recipient", "Orange requires a recipient in international format, such as +2250700000000.");
        var senderName = string.IsNullOrWhiteSpace(message.From) ? options.SenderName : message.From;
        if (senderName is not null && !OrangeSmsRequestMapper.ValidSenderName(senderName))
            return SmsSendResult.Failed(Name, "invalid_sender", "Orange sender names have at most 11 letters, digits or spaces.");
        if (string.IsNullOrWhiteSpace(message.Body))
            return SmsSendResult.Failed(Name, "invalid_message", "Orange requires message text.");

        var authentication = await _tokens.GetAsync(cancellationToken);
        if (authentication.Failure is not null)
            return authentication.Failure;

        var unauthorized = false;
        using var request = OrangeSmsRequestMapper.CreateRequest(message, options, address, senderName, authentication.Token!);
        var result = await JsonSmsSender.SendAsync(factory, HttpClientNames.Orange, request, Name, "Orange",
            (body, status) =>
            {
                unauthorized = status == 401;
                return OrangeSmsResponseMapper.Map(Name, body, status);
            }, cancellationToken);
        // Never replay a message submission automatically; the next send acquires a new token.
        if (unauthorized)
            _tokens.Invalidate(authentication.Token!);
        return result;
    }

    public void Dispose() => _tokens.Dispose();
}
