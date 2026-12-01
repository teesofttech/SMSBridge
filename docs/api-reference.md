---
title: Public API reference
layout: default
---

## Sending and results

Namespace `SmsBridge.Abstractions`.

| API | Usage |
|---|---|
| `ISmsClient.SendAsync(SmsMessage, CancellationToken)` | Send through the configured provider and return a `Task<SmsSendResult>`. The token is optional. |
| `SmsMessage` | Set `To` to one E.164 recipient and `Body` to the SMS text. Set optional `From` to override the sender where supported, `Provider` to override routing, and `Metadata` for adapter-specific values. |
| `SmsSendResult` | Read `Success`, `Provider`, `ProviderMessageId` and `Status`. A failure can supply `ErrorCode`, `ErrorMessage`, `IsTransientFailure` and `MayHaveBeenAccepted`. The `Succeeded` and `Failed` factories are available to provider implementations. |
| `SmsDeliveryStatus` | `Unknown`, `Accepted`, `Queued`, `Sent`, `Delivered`, `Failed` or `Undelivered`. The statuses a send or receipt can report depend on the adapter. |
| `SmsBridgeException` | SDK exception for errors such as invalid message input or an unknown provider name. |

See [results and troubleshooting](troubleshooting.html) for how to act on these values.

## Registration and routing

| API | Usage |
|---|---|
| `SmsBridge.DependencyInjection.SmsBridgeServiceCollectionExtensions.AddSmsBridge` | Register the client, providers and default webhook parsers. Pass an `IConfigurationSection` or an `Action<SmsBridgeOptions>`. Both overloads return a `SmsBridgeBuilder`. |
| `SmsBridge.DependencyInjection.SmsBridgeBuilder` | Chain the named `Use…` extension methods for fluent provider registration. See the [provider guide](providers.html) for the adapter options. |
| `SmsBridge.Options.SmsBridgeOptions` | Set `DefaultProvider` to a registered name. `Providers` holds the entries keyed by name. Set `EnableFailover` and `FailoverProvider` to enable a single fallback attempt. The conventional section name is `SmsBridge`. |
| `SmsBridge.Options.SmsProviderOptions` | Identifies a provider through its `Type`. With configuration-based registration, provide adapter settings next to `Type` or inside `Settings`. |
| `SmsBridge.Abstractions.SmsProviderType` | Enum used for configuration and for resolving a webhook parser. The enum value selects an adapter. The registration name selects an account. |

See [provider routing](switching-providers.html) and [failover](failover.html) for examples.

## Webhooks

Namespace `SmsBridge.Webhooks`.

| API | Usage |
|---|---|
| `SmsWebhookRequest` | Snapshot of the public URL, method, raw body bytes, headers and decoded parameters. |
| `SmsWebhookParserResolver.Resolve(SmsProviderType)` | Get the registered parser for the provider type. |
| `ISmsWebhookParser` | Parses flat parameters with `Parse` or JSON with `ParseJson`, depending on the provider. |
| `SmsWebhookVerifier.VerifyAndParse(SmsWebhookRequest, ISmsWebhookParser)` | Verify a signature with the provider's verifier before parsing. Catch `SmsWebhookValidationException` to handle signature validation failures. |
| `SmsWebhookEvent` | Normalised delivery event with the provider type, message ID, recipient, status, error code, transient flag, timestamp and raw fields when available. |

See the [webhook guide](webhooks.html) for verification examples.

## Diagnostics

`SmsBridge.Observability.SmsBridgeTelemetry.ActivitySourceName` is the name to subscribe to for
send traces. See [logs and traces](troubleshooting.html#logs-and-traces).

The [SDK source](https://github.com/teesofttech/SMSBridge/tree/main/src/SmsBridge) contains the complete signatures and provider-specific options.
