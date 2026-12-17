using System.Globalization;
using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;

namespace SmsBridge.Providers.Orange;

internal static class OrangeSmsResponseMapper
{
    private const string RequestsSegment = "/requests/";

    internal static SmsSendResult Map(string provider, JsonElement body, int httpStatus)
    {
        var success = httpStatus is >= 200 and < 300;
        if (success)
        {
            var id = ResourceId(body.Field("outboundSMSMessageRequest").Text("resourceURL"));
            return id is not null
                ? SmsSendResult.Succeeded(provider, id, SmsDeliveryStatus.Accepted)
                // 2xx without a resource reference: the request may have been created.
                : Uncertain(provider, null, transient: false);
        }

        var numericCode = NumericCode(body);
        var code = ExceptionId(body) ?? numericCode ?? httpStatus.ToString(CultureInfo.InvariantCulture);
        // 42 Expired credentials: the token expired, so the SMS was refused; the next send gets a new token.
        if (httpStatus == 401 && numericCode == "42")
            return SmsSendResult.Failed(provider, code, "Orange refused an expired access token.", isTransient: true);
        // 53 Too many requests is the documented rate-limit refusal, returned with 429 or 403.
        if (httpStatus is 429 or 403 && numericCode == "53")
            return SmsSendResult.Failed(provider, code, "Orange rate-limited the SMS request.", isTransient: true);
        // 408, 5xx (1 Internal error, 5 and 6 capacity, SVC1000 No resources) and a 429 without
        // the documented body: the request may have been processed.
        if (httpStatus is 408 or 429 or >= 500)
            return Uncertain(provider, code, transient: true);
        // 409 (SVC0005 or 69 Conflict): the request may duplicate one that was accepted.
        if (httpStatus == 409)
            return Uncertain(provider, code, transient: false);
        // 400 (SVC000x, 20-28), 401, 403 (POL000x, 50-52), 404 and other 4xx refuse the request.
        if (httpStatus is >= 400 and < 500)
            return SmsSendResult.Failed(provider, code, "Orange rejected the SMS request.");
        // A 3xx: redirects are not followed, but the endpoint may have processed the POST.
        return Uncertain(provider, code, transient: false);
    }

    /// <summary>The last segment of resourceURL, after /requests/, when it is an opaque token.</summary>
    private static string? ResourceId(string? url)
    {
        var index = url?.LastIndexOf(RequestsSegment, StringComparison.Ordinal) ?? -1;
        if (index < 0)
            return null;
        var id = url![(index + RequestsSegment.Length)..];
        return id is { Length: > 0 and <= 128 } && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? id : null;
    }

    /// <summary>The messageId of a serviceException (SVCnnnn) or policyException (POLnnnn).</summary>
    private static string? ExceptionId(JsonElement body)
    {
        var error = body.Field("requestError");
        var id = error.Field("serviceException").Text("messageId") ?? error.Field("policyException").Text("messageId");
        return id is { Length: > 0 and <= 16 } && id.All(char.IsAsciiLetterOrDigit) ? id : null;
    }

    /// <summary>The integer code of Orange's common { code, message, description } error body.</summary>
    private static string? NumericCode(JsonElement body)
    {
        var code = body.Field("code");
        return code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out var value) && value >= 0
            ? value.ToString(CultureInfo.InvariantCulture)
            : null;
    }

    private static SmsSendResult Uncertain(string provider, string? code, bool transient) => new()
    {
        Provider = provider,
        Status = SmsDeliveryStatus.Failed,
        ErrorCode = code,
        ErrorMessage = "Orange acceptance could not be confirmed.",
        IsTransientFailure = transient,
        MayHaveBeenAccepted = true
    };
}
