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

Use the .NET 10 or .NET 11 SDK. The template targets the active SDK by default.

```bash
dotnet new web -n SmsBridgeExample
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

### 3. Send an SMS

Replace `Program.cs` with the following. This endpoint is a local example.
Use an authenticated endpoint and generate verification codes server-side
in an application that handles real logins.

```csharp
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSmsBridge(builder.Configuration.GetSection("SmsBridge"));

var app = builder.Build();

app.MapPost("/send-otp", async (SendOtpRequest request, ISmsClient smsClient, CancellationToken cancellationToken) =>
{
    var result = await smsClient.SendAsync(new SmsMessage
    {
        To = request.PhoneNumber,
        Body = $"Your verification code is {request.Code}"
    }, cancellationToken);

    return result.Success ? Results.Ok(result) : Results.BadRequest(result);
});

app.Run();

public sealed record SendOtpRequest(string PhoneNumber, string Code);
```

Run the app locally. Replace the example destination with a number you can
receive messages on. The call uses your Twilio account.

```bash
dotnet run --launch-profile http -- --urls http://localhost:5157
```

```bash
curl --request POST http://localhost:5157/send-otp \
  --header 'Content-Type: application/json' \
  --data '{"phoneNumber":"+447700900001","code":"123456"}'
```

On success, use `providerMessageId` to correlate the send with delivery
updates when the provider supplies an ID. On failure, inspect `errorCode`
and `errorMessage`. A successful send result means the provider accepted
the message at the reported status. Check delivery separately as needed.

### Register in code

For fluent registration, add `using SmsBridge.Options;` at the top of
`Program.cs` and replace the `AddSmsBridge` line with this block. Keep the
same user secret keys.

```csharp
builder.Services.AddSmsBridge(opts =>
    {
        opts.DefaultProvider = "twilio";
        opts.Providers["twilio"] = new SmsProviderOptions { Type = SmsProviderType.Twilio };
    })
    .UseTwilio("twilio", o =>
    {
        o.AccountSid = builder.Configuration["SmsBridge:Providers:twilio:AccountSid"];
        o.AuthToken  = builder.Configuration["SmsBridge:Providers:twilio:AuthToken"];
        o.From       = builder.Configuration["SmsBridge:Providers:twilio:From"];
    });
```

### Runnable samples

Building the repository samples from source requires the .NET 11 SDK.
The Basic sample can also run on .NET 10. With a .NET 10 SDK, use
the NuGet quick start above to run a standalone app.

- [Basic send and optional verified Twilio callback](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.BasicSample)
- [Switch providers by configuration](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.SwitchProviderSample) (.NET 11)
- [Use a fallback provider](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.FailoverSample) (.NET 11)

---

## Configuration-Based Provider Switching

Configure both providers, then switch by changing one value:

```json
{
  "SmsBridge": {
    "DefaultProvider": "twilio",
    "Providers": {
      "twilio": {
        "Type": "Twilio",
        "AccountSid": "...",
        "AuthToken": "...",
        "From": "+447700900000"
      },
      "vonage": {
        "Type": "Vonage",
        "ApiKey": "...",
        "ApiSecret": "...",
        "From": "MyApp"
      }
    }
  }
}
```

To switch from Twilio to Vonage, change:

```json
"DefaultProvider": "vonage"
```

No application code changes.

---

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

```csharp
builder.Services.AddSmsBridge(opts =>
    {
        opts.DefaultProvider  = "twilio";
        opts.EnableFailover   = true;
        opts.FailoverProvider = "vonage";
        opts.Providers["twilio"] = new SmsProviderOptions { Type = SmsProviderType.Twilio };
        opts.Providers["vonage"] = new SmsProviderOptions { Type = SmsProviderType.Vonage };
    })
    .UseTwilio("twilio", o => { ... })
    .UseVonage("vonage", o => { ... });
```

SMSBridge fails over only when the primary failure is transient and known not to have
accepted the message, such as rate limiting or an explicit provider rejection. It does
not automatically fail over after a connection failure or `5xx` response because the
primary may already have accepted the message and retrying through another provider
could deliver a duplicate.

See [Failover](https://teesofttech.github.io/SMSBridge/failover.html) for the complete safety rules.

---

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
or query values required by each provider's signing scheme. See
[Webhooks](https://teesofttech.github.io/SMSBridge/webhooks.html) for safe ASP.NET Core examples
and provider configuration details.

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
| Beem | Supported on main |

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

---

## Licence

MIT. See [LICENSE](https://github.com/teesofttech/SMSBridge/blob/main/LICENSE).
