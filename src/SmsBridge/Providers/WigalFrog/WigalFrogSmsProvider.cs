using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.WigalFrog;

internal sealed class WigalFrogSmsProvider(string name, WigalFrogOptions options, IHttpClientFactory factory) : ISmsProvider
{
    public string Name { get; } = name;
    public SmsProviderType Type => SmsProviderType.WigalFrog;

    public async Task<SmsSendResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var destination = WigalFrogSmsRequestMapper.GhanaDestination(message.To);
        if (destination is null)
            return SmsSendResult.Failed(Name, "unsupported_destination_format",
                "FROG requires a Ghana recipient in the supported national or international format.");

        // Opaque, unique per attempt; never derive this value from recipient data.
        var messageId = Guid.NewGuid().ToString("N");
        using var request = WigalFrogSmsRequestMapper.CreateRequest(message, options, destination, messageId);
        var result = await JsonSmsSender.SendAsync(factory, HttpClientNames.WigalFrog, request, Name, "Wigal FROG",
            (body, status) => WigalFrogSmsResponseMapper.Map(Name, body, status, messageId), cancellationToken);

        // Retain the submitted reference for reconciliation when acceptance is uncertain.
        if (result.MayHaveBeenAccepted && result.ProviderMessageId is null)
            return new SmsSendResult
            {
                Success = result.Success, Provider = result.Provider, Status = result.Status,
                ProviderMessageId = messageId, ErrorCode = result.ErrorCode, ErrorMessage = result.ErrorMessage,
                IsTransientFailure = result.IsTransientFailure, MayHaveBeenAccepted = true
            };

        return result;
    }
}
