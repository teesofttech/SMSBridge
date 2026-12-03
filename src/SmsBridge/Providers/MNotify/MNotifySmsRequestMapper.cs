using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.Providers.MNotify;

internal static class MNotifySmsRequestMapper
{
    // Ghana national numbers appear in the official quick-send examples.
    internal static string FormatRecipient(string recipient)
    {
        if (recipient.Length == 13 && recipient.StartsWith("+233", StringComparison.Ordinal) &&
            recipient[4..].All(char.IsAsciiDigit))
            return "0" + recipient[4..];
        if (recipient.Length == 12 && recipient.StartsWith("233", StringComparison.Ordinal) &&
            recipient.All(char.IsAsciiDigit))
            return "0" + recipient[3..];
        return recipient;
    }

    internal static HttpRequestMessage CreateRequest(SmsMessage message, MNotifyOptions options, string sender)
    {
        var url = "https://api.mnotify.com/api/sms/quick?key=" + Uri.EscapeDataString(options.ApiKey);
        return JsonSmsSender.CreateRequest(url, new
        {
            recipient = new[] { FormatRecipient(message.To) },
            sender,
            message = message.Body,
            is_schedule = false,
            schedule_date = ""
        });
    }
}
