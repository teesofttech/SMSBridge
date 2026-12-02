---
title: Getting started
layout: default
---

SMSBridge requires .NET 10 or later and supports .NET 11. This guide uses Twilio
for the first send and stays aligned with the [NuGet package README](https://github.com/teesofttech/SMSBridge/blob/main/README.md).
For another gateway, use the [provider guide](providers.html).

## First send with SMSBridge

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


## Continue with SMSBridge

- [Switch providers](switching-providers.html) without changing application sending code.
- [Configure failover](failover.html) and understand when duplicate delivery is possible.
- [Verify delivery webhooks](webhooks.html) before processing untrusted provider callbacks.
- [Interpret send results and troubleshoot](troubleshooting.html) failures.
- [Explore the public SDK API](api-reference.html).

The [Basic sample's verified Twilio callback](https://github.com/teesofttech/SMSBridge/blob/main/samples/SmsBridge.BasicSample/TwilioCallback.cs)
demonstrates request signature verification. A send result indicating acceptance is
not proof of handset delivery.
