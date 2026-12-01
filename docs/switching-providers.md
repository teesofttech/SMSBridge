---
title: Provider routing
layout: default
---

Register each account under a unique name. `DefaultProvider` is the registration name
SMSBridge uses when a message leaves `Provider` unset. Names are case-insensitive and can
describe the accounts, even when both registrations use the same gateway.

```json
{
  "SmsBridge": {
    "DefaultProvider": "transactional",
    "Providers": {
      "transactional": { "Type": "Twilio" },
      "regional": { "Type": "Vonage" }
    }
  }
}
```

Set the settings for each account in your [configuration or secret store](getting-started.html).
For example, set `SmsBridge__Providers__regional__ApiSecret` for the Vonage API secret in
an environment variable. Find the required settings in the [provider guide](providers.html).
Change `DefaultProvider` to `regional` and restart the app to switch the default.

Set `SmsMessage.Provider` to override the default for one message.

```csharp
var result = await smsClient.SendAsync(new SmsMessage
{
    To = "+447700900001",
    Body = "Your order is ready.",
    Provider = "regional"
}, cancellationToken);
```

An unknown provider name raises `SmsBridgeException`. An explicit override bypasses
[automatic failover](failover.html). Check that any sender override and metadata work
with the provider you select.

See the [routing sample](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.SwitchProviderSample)
for a runnable configuration-based example.
