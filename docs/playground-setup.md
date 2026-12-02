---
title: Run the playground with a sandbox
layout: default
---

The [public playground](playground.html) works without an account. It uses sample responses
and keeps the test number and message in the page. The local playground can submit the
same form to eSMS Africa or Voicebip using your own sandbox credentials.

## Start the local playground

Clone the repository and install the .NET 11 SDK. The playground can run on .NET 10 or .NET 11.
From the repository root, run the following command.

```sh
dotnet run --project samples/SmsBridge.Playground --framework net11.0 -- --urls http://127.0.0.1:5184
```

Open [the local playground](http://127.0.0.1:5184/). With no sandbox keys configured, it runs in
simulated mode. To enable a gateway, stop the app, add its settings and restart it in Development
mode with the same command, prefixed by `ASPNETCORE_ENVIRONMENT=Development`. In PowerShell, set
`$env:ASPNETCORE_ENVIRONMENT = "Development"` before running it.

### eSMS Africa

Create a test key from the eSMS Africa dashboard. Test keys start with `esms_test_`. The gateway
simulates delivery without charging your wallet. See the [eSMS Africa test-key documentation](https://docs.esmsafrica.io/docs/api-reference/sms/send#authentication).

```sh
dotnet user-secrets set --project samples/SmsBridge.Playground "Sandbox:EsmsAfrica:ApiKey" "esms_test_REPLACE_ME"
```

### Voicebip

Use a `pk_test_` key, create a sandbox agent, and assign it an SMS-enabled sender from the
`+234800000xxxx` test pool. Use the assigned number as `From`. See the
[Voicebip sandbox documentation](https://docs.voicebip.com/reference/sandbox-mode).

```sh
dotnet user-secrets set --project samples/SmsBridge.Playground "Sandbox:Voicebip:ApiKey" "pk_test_REPLACE_ME"
dotnet user-secrets set --project samples/SmsBridge.Playground "Sandbox:Voicebip:AgentId" "YOUR_SANDBOX_AGENT_ID"
dotnet user-secrets set --project samples/SmsBridge.Playground "Sandbox:Voicebip:From" "+2348000001234"
```

When the app restarts, select **Provider sandbox** and a configured gateway. Use synthetic
test data. The gateway receives the message and number. A queued or accepted response means
the gateway acknowledged the submission. Any delivery status in sandbox mode is simulated.

## Self-host the playground

For a private deployment, serve the playground behind HTTPS and an authenticated reverse proxy.
Require authentication for the UI and every `/api/sandbox` route. The sample relies on the proxy
for authentication. The app accepts loopback host names by default. If the proxy forwards a
different host name, set `AllowedHosts` to your playground's specific host name.
Keep the application listener private and supply credentials through the host's secret store using the `Sandbox__EsmsAfrica__ApiKey` or `Sandbox__Voicebip__ApiKey`,
`Sandbox__Voicebip__AgentId` and `Sandbox__Voicebip__From` environment variables. The app keeps
credentials on the server and rejects live keys. Keep request body and header logging disabled.

## Run the C# example

With the .NET 10 or .NET 11 SDK, create a console app and install the SmsBridge NuGet package.
Both playground gateways are available in the package.

```sh
dotnet new console -o PlaygroundExample
cd PlaygroundExample
dotnet add package SmsBridge --version {{ site.data['provider-directory'].nuget_version }}
```

Replace `Program.cs` with the C# example from the playground. Set `PLAYGROUND_API_KEY` in the
console app's environment. For Voicebip, also set `PLAYGROUND_AGENT_ID` and `PLAYGROUND_FROM`
to the sandbox agent ID and test sender. For eSMS Africa, `PLAYGROUND_FROM` is optional.
Run `dotnet run` and inspect the mapped `SmsSendResult`.

See [send results and troubleshooting](troubleshooting.html) for status and error details.
