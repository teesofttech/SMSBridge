---
title: Webhooks
layout: default
---

SMSBridge authenticates provider callbacks and parses their payloads into a normalised
`SmsWebhookEvent`. Always use `VerifyAndParse(...)` for an untrusted HTTP request. Calling a
parser directly does not authenticate the payload.

`SmsWebhookRequest` takes a snapshot of the exact public URL, HTTP method, raw body, headers,
and decoded form or query parameters. Keep the JSON body byte-for-byte intact until verification.
Behind a proxy, pass the public URL configured with the provider.

## ASP.NET Core form callback

The [Basic sample](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.BasicSample)
includes a runnable Twilio callback endpoint and setup instructions.

Twilio, Vonage, and Plivo use flat form or query values. This example verifies a Twilio status
callback before parsing it. Both examples use `SmsBridge.Abstractions` and `SmsBridge.Webhooks`.
Configure the URLs and verification credentials through configuration or a secret store.

```csharp
app.MapPost("/webhooks/twilio", async (
    HttpRequest request,
    SmsWebhookParserResolver resolver,
    IConfiguration configuration) =>
{
    var form = await request.ReadFormAsync();
    var parameters = form.ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
    var headers = request.Headers.ToDictionary(pair => pair.Key, pair => pair.Value.ToString());

    var webhook = new SmsWebhookRequest(
        configuration["Twilio:WebhookUrl"]!, // Exact public URL configured in Twilio
        request.Method,
        ReadOnlyMemory<byte>.Empty,
        headers,
        parameters);

    var verifier = new TwilioWebhookVerifier(configuration["Twilio:AuthToken"]!);

    try
    {
        var parser = resolver.Resolve(SmsProviderType.Twilio);
        var evt = verifier.VerifyAndParse(webhook, parser);

        // Persist or queue evt here.
        return Results.Ok();
    }
    catch (SmsWebhookValidationException)
    {
        return Results.Unauthorized();
    }
});
```

For a Vonage GET callback, take `parameters` from `request.Query` and use
`VonageWebhookVerifier`. For Plivo, use `PlivoWebhookVerifier` with the account or subaccount
auth token that generated `X-Plivo-Signature-V2`.

## ASP.NET Core JSON callback

Sinch and Telnyx signatures cover the unmodified request body. Capture the body as bytes and
let `VerifyAndParse(...)` decode it after verification.

```csharp
app.MapPost("/webhooks/telnyx", async (
    HttpRequest request,
    SmsWebhookParserResolver resolver,
    IConfiguration configuration) =>
{
    await using var buffer = new MemoryStream();
    await request.Body.CopyToAsync(buffer);

    var headers = request.Headers.ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
    var webhook = new SmsWebhookRequest(
        configuration["Telnyx:WebhookUrl"]!,
        request.Method,
        buffer.ToArray(),
        headers);

    var verifier = new TelnyxWebhookVerifier(configuration["Telnyx:PublicKey"]!);

    try
    {
        var parser = resolver.Resolve(SmsProviderType.Telnyx);
        var evt = verifier.VerifyAndParse(webhook, parser);
        // Persist or queue evt here.
        return Results.Ok();
    }
    catch (SmsWebhookValidationException)
    {
        return Results.Unauthorized();
    }
});
```

## Signature support

| Provider | Verifier | Authenticated data | Replay handling |
|---|---|---|---|
| Twilio | `TwilioWebhookVerifier` | Exact URL and all form parameters; HMAC-SHA1 | Deduplicate by message/event ID |
| Vonage | `VonageWebhookVerifier` | All parameters except `sig`; HMAC-SHA256 or HMAC-SHA512 | Unix `timestamp`; five-minute default window |
| Plivo | `PlivoWebhookVerifier` | Exact base URL and V2 nonce; HMAC-SHA256 | Persist V2 nonces or deduplicate event IDs |
| Sinch | `SinchWebhookVerifier` | Raw body, nonce, and timestamp; HMAC-SHA256 | Unix timestamp; five-minute default window |
| Telnyx | `TelnyxWebhookVerifier` | Timestamp and raw body; Ed25519 | Unix timestamp; five-minute default window |

The Vonage, Sinch, and Telnyx constructors accept a custom `replayWindow`. Their default is
five minutes and requests outside the window, including requests too far in the future, are
rejected. Timestamp windows limit replay exposure but do not guarantee single use; store seen
nonces or provider event IDs when an endpoint must reject every duplicate.

Signature byte comparisons use constant-time operations. Telnyx verification uses the public
key from the Telnyx portal, encoded as Base64. Do not use the private API credential.

### Provider configuration notes

- Vonage signed SMS callbacks are opt-in. Ask Vonage support to enable them, select SHA-256
  HMAC or SHA-512 HMAC in the dashboard, and pass the signature secret rather than the API
  secret.
- Sinch SMS callback authentication must be enabled for the account. Pass the callback signing
  secret, not the SMS API token.
- The Plivo verifier validates `X-Plivo-Signature-V2`. If you validate the main-account
  `X-Plivo-Signature-Ma-V2` header instead, use Plivo's own SDK until SMSBridge adds an explicit
  main-account mode.
- Use HTTPS for every callback endpoint and keep signing secrets outside source control.

See the provider specifications.
[Twilio](https://www.twilio.com/docs/usage/webhooks/webhooks-security),
[Vonage](https://developer.vonage.com/en/getting-started/concepts/signing-messages),
[Plivo](https://docs.plivo.com/docs/messaging/concepts/signature-validation),
[Sinch](https://developers.sinch.com/docs/sdks/node/sdk-reference-docs), and
[Telnyx](https://developers.telnyx.com/docs/development/api-fundamentals/webhooks/receiving-webhooks).

## Supported webhook providers

| Provider | Verified delivery events | Payload | Where to configure the callback |
|---|---|---|---|
| Twilio | Yes | Form | Set `StatusCallbackUrl` on the SMSBridge provider |
| Vonage | Yes | Query or form | Set the delivery receipt URL in the Vonage account |
| Plivo | Yes | Form | Set `CallbackUrl` on the SMSBridge provider |
| Sinch | Yes | JSON | Set `CallbackUrl` on the SMSBridge provider |
| Telnyx | Yes | JSON | Set the URL on the Telnyx Messaging Profile |

Only these five providers have built-in verified delivery parsing. Configure Vonage SMS
callbacks with the `GET` or `POST` webhook format. SMSBridge registers the parsers through
`AddSmsBridge`. Create the matching verifier with the signing credentials for the provider
account receiving the callback.

SMSBridge currently has no built-in parser for inbound SMS content. If you need incoming SMS,
follow your provider's integration guide. MessageBird delivery parsing is planned.

Use the registered provider name and `SmsSendResult.ProviderMessageId` when recording an outbound
send. Match the callback's `MessageId` to that record within the provider account that received
the event. Store delivery events idempotently and keep raw webhook data out of application logs.

See the [webhook API reference](api-reference.html#webhooks) and
[callback troubleshooting](troubleshooting.html#delivery-callbacks).
