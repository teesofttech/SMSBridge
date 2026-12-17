# SMSBridge

**Install one SDK. Send SMS through multiple providers. Switch anytime.**

SMSBridge is a provider-agnostic .NET SDK for sending SMS messages through multiple providers using one clean API.

SMSBridge is not a messaging platform. It is a developer SDK that gives .NET applications one clean interface for sending SMS through multiple providers.

---

## Why SMSBridge?

Every SMS provider has a different SDK, a different API shape, and different error codes.

If you use Twilio today and need to switch to Vonage tomorrow, you rewrite your SMS code.

SMSBridge solves this. You install one package. You write to one interface. You switch providers by changing one configuration value.

---

## Installation

SMSBridge requires .NET 10 or later and targets .NET 10 and .NET 11.

```bash
dotnet add package SmsBridge
```

## Documentation

Documentation is available at:

https://teesofttech.github.io/SMSBridge/

---

## Quick Start

### 1. Create a local ASP.NET Core app

Use the .NET 10 or .NET 11 SDK. Select the target explicitly so the generated project matches a framework supported by the package.

```bash
dotnet new web -n SmsBridgeExample -f net10.0
cd SmsBridgeExample
dotnet add package SmsBridge
dotnet user-secrets init
```

### 2. Configure Twilio

Add this section to `appsettings.json`.

```json
{
  "SmsBridge": {
    "DefaultProvider": "twilio",
    "Providers": {
      "twilio": {
        "Type": "Twilio"
      }
    }
  }
}
```

Use .NET user secrets for local credentials and the Twilio sender number.
Replace the placeholders with your own values.

```bash
dotnet user-secrets set "SmsBridge:Providers:twilio:AccountSid" "YOUR_ACCOUNT_SID"
dotnet user-secrets set "SmsBridge:Providers:twilio:AuthToken" "YOUR_AUTH_TOKEN"
dotnet user-secrets set "SmsBridge:Providers:twilio:From" "YOUR_TWILIO_NUMBER"
```

### 3. Send a message

Replace `Program.cs` with this complete minimal ASP.NET Core example. It uses
the configuration-based registration above, injects `ISmsClient`, and checks
the provider's result rather than treating a successful HTTP call as delivery.
The endpoint is for local testing only: protect any production sending
endpoint with authentication, authorisation, rate limiting and abuse controls.

```csharp
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSmsBridge(builder.Configuration.GetSection("SmsBridge"));

var app = builder.Build();

app.MapPost("/send", async (
    SendRequest request,
    ISmsClient smsClient,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.PhoneNumber) ||
        string.IsNullOrWhiteSpace(request.Message))
    {
        return Results.BadRequest(new { error = "PhoneNumber and Message are required." });
    }

    var result = await smsClient.SendAsync(new SmsMessage
    {
        To = request.PhoneNumber,
        Body = request.Message
    }, cancellationToken);

    if (!result.Success)
    {
        // Record provider diagnostics securely on the server, not in the API response.
        return Results.Problem(
            title: "The SMS provider did not accept the message.",
            statusCode: StatusCodes.Status502BadGateway);
    }

    return Results.Ok(new
    {
        provider = result.Provider,
        messageId = result.ProviderMessageId,
        status = result.Status.ToString()
    });
});

app.Run();

public sealed record SendRequest(string PhoneNumber, string Message);
```

Start the example locally:

```bash
dotnet run -- --urls http://localhost:5157
```

Then send a request from another terminal. Replace the destination with a number
you own and can receive messages on.

```bash
curl --request POST http://localhost:5157/send \
  --header 'Content-Type: application/json' \
  --data '{"phoneNumber":"+447700900001","message":"Hello from SMSBridge"}'
```

A successful `SmsSendResult` means the provider has accepted the request
at the reported `Status`; it does **not** guarantee that the recipient has
received the message. `ProviderMessageId` can be null, and can be used for
delivery correlation when supplied. On failure, inspect `ErrorCode`,
`ErrorMessage`, `IsTransientFailure` and `MayHaveBeenAccepted`. If
`MayHaveBeenAccepted` is true, a retry can send a duplicate.

For deployment, use your host's secret store or environment variables such as
`SmsBridge__Providers__twilio__AuthToken`. Never commit credentials.


### Alternative: fluent registration

The quick-start app also supports fluent provider registration. Add
`using SmsBridge.Options;` to the same `Program.cs` and replace its
`AddSmsBridge` statement with the following. The endpoint and
`ISmsClient.SendAsync` call remain unchanged. Credentials still come
from user secrets or another configuration provider.

```csharp
builder.Services.AddSmsBridge(options =>
    {
        options.DefaultProvider = "twilio";
        options.Providers["twilio"] = new SmsProviderOptions
        {
            Type = SmsProviderType.Twilio
        };
    })
    .UseTwilio("twilio", options =>
    {
        options.AccountSid = builder.Configuration["SmsBridge:Providers:twilio:AccountSid"];
        options.AuthToken = builder.Configuration["SmsBridge:Providers:twilio:AuthToken"];
        options.From = builder.Configuration["SmsBridge:Providers:twilio:From"];
    });
```

All the necessary using directives are `SmsBridge.Abstractions`,
`SmsBridge.DependencyInjection`, and, for fluent registration,
`SmsBridge.Options`. Missing credentials cause provider registration to
fail. Configure those values before starting the app.


### Runnable samples

The SDK and Basic sample target both .NET 10 and .NET 11. Run the Basic sample
with `dotnet run --project samples/SmsBridge.BasicSample -f net10.0` or
`-f net11.0`. The switch-provider and failover samples target .NET 11,
so building those projects requires the .NET 11 SDK. Samples in this repository
reference the SDK project; the standalone quick start above installs the NuGet package.

- [Basic send and optional verified Twilio callback](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.BasicSample)
- [Switch providers by configuration](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.SwitchProviderSample) (.NET 11)
- [Use a fallback provider](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.FailoverSample) (.NET 11)

---

## Configuration-Based Provider Switching

Register multiple providers by adding them to `appsettings.json`. Keep credentials
out of the file; use user secrets, environment variables or a managed secret store.

```json
{
  "SmsBridge": {
    "DefaultProvider": "twilio",
    "Providers": {
      "twilio": { "Type": "Twilio" },
      "vonage": { "Type": "Vonage" }
    }
  }
}
```

```bash
dotnet user-secrets set "SmsBridge:Providers:vonage:ApiKey" "YOUR_VONAGE_API_KEY"
dotnet user-secrets set "SmsBridge:Providers:vonage:ApiSecret" "YOUR_VONAGE_API_SECRET"
dotnet user-secrets set "SmsBridge:Providers:vonage:From" "YOUR_SENDER_ID"
```

Keep the same `AddSmsBridge(builder.Configuration.GetSection("SmsBridge"))`
registration from the quick start. To switch, change `DefaultProvider` to
`"vonage"`, with no changes to your sending code. Both providers must be
configured with valid credentials.

For a multi-provider runnable project, see the
[provider-switching sample](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.SwitchProviderSample)
(.NET 11).


## Per-Message Provider Override

```csharp
await smsClient.SendAsync(new SmsMessage
{
    To       = "+447700900000",
    Body     = "Hello",
    Provider = "vonage"   // override for this message only
});
```

---

## Failover

For automatic failover, configure a primary and fallback provider and their
credentials. This example uses **configuration-based registration** with
the same `appsettings.json` and secret settings from the provider-switching
section:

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

```csharp
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;

// Inside Program.cs, after creating the WebApplicationBuilder:
builder.Services.AddSmsBridge(builder.Configuration.GetSection("SmsBridge"));

// Use the same ISmsClient.SendAsync call from the quick start.
```

The primary provider's failure must be transient **and** known not to have
accepted the message. SMSBridge suppresses failover for ambiguous connection
failures or server errors if `MayHaveBeenAccepted` is true, avoiding
potential duplicate deliveries. Explicit per-message provider overrides do
not trigger automatic failover.

See the runnable [failover sample](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.FailoverSample)
(.NET 11) and the [failover rules](https://teesofttech.github.io/SMSBridge/failover.html).


## Delivery Status Callbacks

Callback URLs can be configured for providers that support per-message delivery reports:

```csharp
.UseTwilio("twilio", o =>
{
    // credentials omitted
    o.StatusCallbackUrl = "https://example.com/webhooks/twilio";
})
.UsePlivo("plivo", o =>
{
    // credentials omitted
    o.CallbackUrl = "https://example.com/webhooks/plivo";
})
.UseSinch("sinch", o =>
{
    // credentials omitted
    o.BaseUrl = "https://eu.sms.api.sinch.com"; // defaults to US
    o.CallbackUrl = "https://example.com/webhooks/sinch";
});
```

Twilio, Vonage, and Plivo callbacks use flat key/value payloads. Sinch and Telnyx callbacks
use JSON payloads. Authenticate untrusted callbacks with the provider-specific verifier and
`VerifyAndParse(...)`; calling `Parse(...)` or `ParseJson(...)` directly does not verify the
sender. The verification request preserves the exact public URL, headers, raw body, and form
or query values required by each provider's signing scheme. See the [verified Twilio callback implementation](https://github.com/teesofttech/SMSBridge/blob/main/samples/SmsBridge.BasicSample/TwilioCallback.cs) and
[Webhooks](https://teesofttech.github.io/SMSBridge/webhooks.html) for complete ASP.NET Core examples,
signature checks, exact public URL handling and provider configuration.

---

## Diagnostics and privacy

SMSBridge logs provider names, outcomes, error details and provider message IDs for
operational diagnosis. It does not log message bodies or recipient phone numbers, and
its OpenTelemetry activities do not contain recipient-derived hashes or correlation
values.

Masking and unkeyed hashes should not be treated as anonymisation: phone-number inputs
have a small, enumerable search space and can still be correlated or reversed. If an
application needs recipient-level correlation, create an opaque, application-controlled
identifier that is not derived from the phone number, apply an appropriate retention
policy, and treat that identifier as potentially personal data.

---

## Supported Providers

The 45 released providers below are available in [SmsBridge v0.12.0](https://www.nuget.org/packages/SmsBridge/0.12.0).
See the [provider setup guide](https://teesofttech.github.io/SMSBridge/providers.html) for account requirements and provider-specific scope.

| Provider | Status |
|---|---|
| Twilio | Supported |
| Vonage | Supported |
| Sinch | Supported |
| Plivo | Supported |
| Telnyx | Supported |
| MessageBird | Supported |
| AWS SNS | Supported |
| Infobip | Supported |
| SmartSMSSolutions | Supported |
| Termii | Supported |
| Unifonic | Supported |
| Africa's Talking | Supported |
| Arkesel (SMS V2) | Supported |
| seven.io | Supported |
| Textmagic | Supported |
| Esendex | Supported |
| LINK Mobility (Common Platform) | Supported |
| Exotel | Supported |
| XCall | Supported |
| Jusibe | Supported |
| Mesaj | Supported |
| Voicebip | Supported |
| KudiSMS (Corporate SMS) | Supported |
| Sendexa | Supported |
| eSMS Africa | Supported |
| Celcom Africa | Supported |
| NextSMS | Supported |
| WinSMS | Supported |
| ClickSend | Supported |
| CM.com | Supported |
| Kaleyra | Supported |
| Beem | Supported |
| Textbelt | Supported |
| Wigal FROG | Supported |
| mNotify | Supported |
| BulkSMS.com | Supported |
| CEQUENS | Supported |
| Taqnyat | Supported |
| D7 Networks | Supported |
| MSG91 (template SMS) | Supported |
| Route Mobile (SGN JSON) | Supported |
| Bandwidth | Supported; OAuth client credentials |
| DIDWW | Supported |
| Semaphore | Supported |
| Gupshup (Enterprise SMS) | Supported |
| SMSPortal (REST v3) | Unreleased |
| Sendly | Unreleased |
| Telerivet | Unreleased |
| Hubtel (Quick Send SMS) | Unreleased |
| GatewayAPI (Mobile Messaging SMS/RCS) | Unreleased |
| 46elks | Unreleased |
| BulkSMSNigeria | Unreleased |
| MultiTexter | Unreleased |
| The SMS Works | Unreleased |
| FireText | Unreleased |
| SignalWire | Unreleased |
| Telesign | Unreleased |
| SMSBoosting | Unreleased |
| Sendchamp | Unreleased |
| Clickatell (One API) | Unreleased |
| SMSLive247 | Unreleased |
| Eudor | Unreleased |
| Sendozi | Unreleased |
| Orange SMS Africa and Middle East | Unreleased |
| Advanta Africa | Unreleased |
| SMSLeopard | Unreleased |
| Onfon Media | Unreleased |

---

## Roadmap

- OpenTelemetry metrics
- Database outbox pattern
- Advanced retry policies
- Background processing

---

## Target Frameworks

- .NET 10 (minimum)
- .NET 11

If your application still targets .NET 8 or 9, stay on the latest compatible
SMSBridge release until you can retarget your application to .NET 10 or 11.

---

## Contributing

Contributions are welcome. See [CONTRIBUTING.md](https://github.com/teesofttech/SMSBridge/blob/main/CONTRIBUTING.md) for guidance.

### Contributors

Thank you to everyone who has contributed to SMSBridge.

| Contributor | Contributions |
|---|---|
| [@teesofttech](https://github.com/teesofttech) | Maintainer: SDK design, most providers, reviews and releases |
| [@NikolajZilcov](https://github.com/NikolajZilcov) | DIDWW provider [#229](https://github.com/teesofttech/SMSBridge/pull/229) (issue [#150](https://github.com/teesofttech/SMSBridge/issues/150)); default-provider, webhook-parser and telemetry fixes [#83](https://github.com/teesofttech/SMSBridge/pull/83); documentation fixes [#67](https://github.com/teesofttech/SMSBridge/pull/67), [#68](https://github.com/teesofttech/SMSBridge/pull/68) |
| [@PetJs](https://github.com/PetJs) | Semaphore provider [#230](https://github.com/teesofttech/SMSBridge/pull/230) (issue [#169](https://github.com/teesofttech/SMSBridge/issues/169)) |
| [@rulez22](https://github.com/rulez22) | Gupshup Enterprise SMS provider [#231](https://github.com/teesofttech/SMSBridge/pull/231) (issue [#22](https://github.com/teesofttech/SMSBridge/issues/22)) |
| [@hafolabi](https://github.com/hafolabi) | HTTP response disposal for Twilio, Vonage, Plivo, Sinch and Telnyx, and the provider registration table [#236](https://github.com/teesofttech/SMSBridge/pull/236) |
| [@theGhostD](https://github.com/theGhostD) | Sendly and Telerivet providers [#237](https://github.com/teesofttech/SMSBridge/pull/237) (issues [#172](https://github.com/teesofttech/SMSBridge/issues/172), [#195](https://github.com/teesofttech/SMSBridge/issues/195)) |
| [@enorayu](https://github.com/enorayu) | SMSBoosting provider [#244](https://github.com/teesofttech/SMSBridge/pull/244) |

---

## Licence

MIT. See [LICENSE](https://github.com/teesofttech/SMSBridge/blob/main/LICENSE).
