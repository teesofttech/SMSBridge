---
title: Getting started
layout: default
---

SMSBridge requires .NET 10 or later and supports .NET 11. The example below uses Twilio. For another gateway, use its entry in the [provider guide](providers.html).

## 1. Create a local ASP.NET Core app

Use the .NET 10 or .NET 11 SDK. The template targets the active SDK by default.

```bash
dotnet new web -n SmsBridgeExample
cd SmsBridgeExample
dotnet add package SmsBridge
dotnet user-secrets init
```

## 2. Configure Twilio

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

## 3. Send an SMS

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

For deployment, supply credentials through your host's secret store or through environment variables such as
`SmsBridge__Providers__twilio__AuthToken`. Keep credential values out of source control.

## Register in code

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

## Runnable samples

Building the repository samples from source requires the .NET 11 SDK.
The Basic sample can also run on .NET 10. With a .NET 10 SDK, use
the NuGet quick start above to run a standalone app.

- [Basic send and optional verified Twilio callback](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.BasicSample)
- [Switch providers by configuration](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.SwitchProviderSample) (.NET 11)
- [Use a fallback provider](https://github.com/teesofttech/SMSBridge/tree/main/samples/SmsBridge.FailoverSample) (.NET 11)

See [results and troubleshooting](troubleshooting.html) for send failures and [webhooks](webhooks.html) for delivery updates.
