---
title: Send results and troubleshooting
layout: default
---

## Read a send result

| What you see | What to check |
|---|---|
| `Success = true` | The provider acknowledged the submission at the returned `Status`. Track final delivery with a receipt or the provider dashboard. |
| `Success = false` | Inspect `ErrorCode` and `ErrorMessage`. They are provider-specific and may be absent. |
| `MayHaveBeenAccepted = true` | Check the provider's records before resending. The original submission may still be delivered. |
| Missing `ProviderMessageId` | Some responses carry no identifier. For example, seven.io's plain-text send response returns an acceptance code. |

Record the result's provider name and message ID when available. Follow the
[failover rules](failover.html) before deciding whether to send again.

## Configuration and send failures

- **Provider missing at startup or first use.** Check the provider's `Type`, its required
  settings and the names in `DefaultProvider` and `FailoverProvider`. With fluent registration,
  add the matching `Use…` call. Configuration validation can raise an
  `OptionsValidationException` or `SmsBridgeException`.
- **Authentication failure.** Check that the credentials belong to the same account, regional
  endpoint and environment. Use the exact option names in the [provider guide](providers.html).
- **Recipient or sender rejection.** Use one E.164 recipient, check whether the provider
  serves the destination and verify approval for the sender or route. Trial accounts may
  restrict which numbers can receive messages.
- **Cancellation.** Pass a cancellation token and handle `OperationCanceledException` when
  cancellation is requested. If the request was already in flight, reconcile the submission before resending.

## Delivery callbacks

- **Signature validation fails.** Check the provider's signing credentials, callback format
  and exact public URL. Pass the original bytes for JSON webhooks. For timestamped signatures,
  check the server clock. See [signature support](webhooks.html#signature-support).
- **Accepted but no delivery update.** Check whether SMSBridge has a delivery parser for your
  provider, whether the provider has a callback URL and whether it can reach your endpoint.
  Compare the SDK result with the provider dashboard using the returned message ID.
- **Duplicate delivery updates.** Make processing idempotent using the provider's event ID
  or a suitable event key for the provider and account. Several updates can share a message ID.

## Logs and traces

Set the logging level for `SmsBridge` to `Information` to see the selected provider, send outcome
and any failover attempt. Review log access and redaction since providers may include details
about a submission in error text.

To collect send spans, subscribe to the `SmsBridge` activity source. In an application that
already configures OpenTelemetry tracing, add `.AddSource(SmsBridgeTelemetry.ActivitySourceName)`
to the tracer provider builder and import `SmsBridge.Observability`. The `sms.send` span's
`sms.provider` and `sms.success` tags describe the primary attempt. Check logs and the returned
result for the fallback outcome.
