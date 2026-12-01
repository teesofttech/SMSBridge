# Basic SMSBridge sample

This sample uses configuration-based registration to send through Twilio.
Use the .NET 11 SDK to build it from source because restore evaluates both
target frameworks. To run the sample on .NET 10, also install the ASP.NET
Core 10 runtime. If you have only the .NET 10 SDK, use the
[NuGet quick start](https://github.com/teesofttech/SMSBridge#quick-start)
to build a standalone app.

Run the commands below from this directory.

```bash
dotnet user-secrets init
dotnet user-secrets set "SmsBridge:Providers:twilio:AccountSid" "YOUR_ACCOUNT_SID"
dotnet user-secrets set "SmsBridge:Providers:twilio:AuthToken" "YOUR_AUTH_TOKEN"
dotnet user-secrets set "SmsBridge:Providers:twilio:From" "YOUR_TWILIO_NUMBER"
dotnet run --framework net10.0
```

Use `--framework net11.0` to run on .NET 11. Replace the placeholders
with your own credentials and sender. The HTTP profile listens on
`http://localhost:5157`. In the included `.http` request, replace the
placeholder destination with a number you can receive SMS on before sending.

## Verify a Twilio status callback

Set `Twilio:WebhookUrl` to the exact public HTTPS URL configured in Twilio,
including the `/webhooks/twilio` route. If you want Twilio to send delivery
callbacks for messages from this sample, set
`SmsBridge:Providers:twilio:StatusCallbackUrl` to the same URL.
The route returns HTTP 204 after verifying and parsing a signed callback,
and HTTP 401 for an invalid signature.

[Webhook verification guide](https://teesofttech.github.io/SMSBridge/webhooks.html)
