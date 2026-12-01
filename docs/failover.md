---
title: Failover
layout: default
---

Failover lets SMSBridge make one additional send attempt through a fallback provider when the
primary send fails before acceptance and reports a transient failure.

Register both names and add the failover settings under `SmsBridge`. Supply each
provider's [credentials and sender settings](providers.html) separately.

```json
{
  "SmsBridge": {
    "DefaultProvider": "twilio",
    "EnableFailover": true,
    "FailoverProvider": "vonage",
    "Providers": {
      "twilio": { "Type": "Twilio" },
      "vonage": { "Type": "Vonage" }
    }
  }
}
```

For fluent registration, set `EnableFailover` and `FailoverProvider` in the
`AddSmsBridge` options callback and register each provider with its `Use…` method.
Use a different registered name for the fallback. Check that the destination,
message and any sender override are valid for both providers.

## When failover runs

- An explicit transient rejection, such as rate limiting, can trigger failover when the adapter
  reports `IsTransientFailure = true` and `MayHaveBeenAccepted = false`.
- Adapters that distinguish DNS resolution errors can fail over because the request never reached the gateway.
- Timeouts, ambiguous connection failures and server errors can leave acceptance uncertain.
  A result with `MayHaveBeenAccepted = true` suppresses automatic failover.
- Permanent failures, explicit `SmsMessage.Provider` overrides and delivery failures received
  after the send has returned all stay outside automatic failover.

## After a send

`SmsSendResult.Provider` identifies the provider for the returned attempt. If SMSBridge tries
the fallback, the result describes that attempt, whether it succeeds or fails.

When `MayHaveBeenAccepted` is true, reconcile the attempt against provider records before
resending. A manual retry of an ambiguous attempt can create a duplicate. Use your application's
send records and any provider message ID to track what happened.

See the [failover sample](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.FailoverSample)
and [send results and troubleshooting](troubleshooting.html).
