---
title: Providers
layout: default
---

# Providers

## Twilio

```csharp
.UseTwilio("twilio", o =>
{
    o.AccountSid = "ACxxxxxxxx";
    o.AuthToken  = "xxxxxxxx";
    o.From       = "+15551234567";
    o.StatusCallbackUrl = "https://example.com/webhooks/twilio"; // optional
})
```

Uses the Twilio REST API directly. No official Twilio SDK dependency.

## Vonage

```csharp
.UseVonage("vonage", o =>
{
    o.ApiKey    = "xxxxxxxx";
    o.ApiSecret = "xxxxxxxx";
    o.From      = "MyApp";
})
```

Uses the Vonage SMS API v1 directly. No official Vonage SDK dependency.

## Sinch

```csharp
.UseSinch("sinch", o =>
{
    o.ServicePlanId = "xxxxxxxx";
    o.ApiToken      = "xxxxxxxx";
    o.From          = "+15551234567";
    o.BaseUrl       = "https://us.sms.api.sinch.com";
    o.CallbackUrl   = "https://example.com/webhooks/sinch"; // optional
})
```

Uses the Sinch SMS REST API directly. No official Sinch SDK dependency.

## Plivo

```csharp
.UsePlivo("plivo", o =>
{
    o.AuthId    = "MAXXXXXXXX";
    o.AuthToken = "xxxxxxxx";
    o.From      = "+15551234567";
    o.CallbackUrl = "https://example.com/webhooks/plivo"; // optional
})
```

Uses the Plivo SMS REST API directly. No official Plivo SDK dependency.

## Telnyx

```csharp
.UseTelnyx("telnyx", o =>
{
    o.ApiKey = "KEYxxxxxxxx";
    o.From   = "+15551234567";
})
```

Uses the Telnyx messaging REST API directly. No official Telnyx SDK dependency.
Telnyx supports a per-message `webhook_url`, but SMSBridge does not send one, so
configure delivery webhooks on the Telnyx Messaging Profile.

## MessageBird

```csharp
.UseMessageBird("messagebird", o =>
{
    o.AccessKey = "live_xxxxxxxx";
    o.From      = "MyApp";
})
```

Uses the MessageBird SMS API directly with `AccessKey` authentication. SMSBridge
submits URL-encoded message fields and requests automatic GSM/Unicode data coding.

## AWS SNS

```csharp
.UseAwsSns("aws-sns", o =>
{
    o.AccessKeyId     = "AKIAxxxxxxxx";
    o.SecretAccessKey = "xxxxxxxx";
    o.Region          = "us-east-1";
    o.SenderId        = "MyApp"; // optional
})
```

Calls the Amazon SNS `Publish` action at `https://sns.{Region}.amazonaws.com/` with
POST form data signed with AWS Signature Version 4. No AWS SDK dependency.
`SenderId` is sent as the `AWS.SNS.SMS.SenderID` message attribute and can be
overridden per message with `SmsMessage.From`.

## Infobip

```csharp
.UseInfobip("infobip", o =>
{
    o.ApiKey  = "your-api-key";
    o.BaseUrl = "https://xxxxx.api.infobip.com";
    o.From    = "MyApp";
})
```

Uses Infobip's current SMS API v3 endpoint with `App` API-key authentication.
The base URL is account-specific and must be an absolute HTTPS URL.

## Termii

```csharp
.UseTermii("termii", o =>
{
    o.ApiKey  = "your-api-key";
    o.From    = "MyApp";
    o.Channel = "generic"; // optional, defaults to generic
    o.BaseUrl = "https://api.ng.termii.com"; // optional regional/account base URL
})
```

Uses Termii's Messaging API with JSON request bodies. SMSBridge submits the
documented `api_key`, `to`, `from`, `sms`, `type`, and `channel` fields.
`type` defaults to `plain`; `channel` defaults to `generic` and can be
overridden per message through metadata.

## SmartSMSSolutions

```csharp
.UseSmartSms("smart-sms", o =>
{
    o.Token = "your-token";
    o.From  = "SmsBridge";
})
```

Uses SmartSMSSolutions' API-x SMS endpoint with POST form data. SMSBridge
submits the documented `token`, `sender`, `to`, `message`, `type`, `routing`,
and `ref_id` fields. `type` defaults to `0`, `routing` defaults to `3`, and
`ref_id`, `simserver_token`, `dlr_timeout`, and `schedule` can be supplied
through message metadata.

## Unifonic

```csharp
.UseUnifonic("unifonic", o =>
{
    o.AppSid = "your-app-sid";
    o.From   = "MyApp";
})
```

Uses Unifonic's `https://el.cloud.unifonic.com/rest/SMS/messages` endpoint with
POST and Basic authentication using the `AppSid`. SMSBridge sends `AppSid`,
`SenderID`, `Recipient`, `Body`, and `responseType` as query-string parameters
and strips a leading `+` or `00` from the recipient. `CorrelationID`,
`baseEncode`, `statusCallback`, and `async` can be supplied through message metadata.

## Africa's Talking

```csharp
.UseAfricasTalking("africas-talking", o =>
{
    o.Username = "your-username";
    o.ApiKey = "your-api-key";
    o.From = "SmsBridge"; // optional
});
```

Uses Africa's Talking's legacy bulk SMS endpoint with POST form data.
SMSBridge submits the documented `username`, `to`, `message`, and optional
`from` fields, authenticates with the `apiKey` request header, and supports
`bulkSMSMode`, `enqueue`, `keyword`, `linkId`, and `retryDurationInHours`
through message metadata.

## Arkesel (SMS V2)

```csharp
.UseArkesel("arkesel", o =>
{
    o.ApiKey = "your-api-key";
    o.Sender = "MyApp";
    o.UseCase = "transactional"; // optional, for Nigerian traffic
})
```

SMSBridge sends outbound messages through Arkesel's SMS V2 endpoint at
`https://sms.arkesel.com/api/v2/sms/send`. It puts the API key in the `api-key`
header and sends the sender, message and recipient in the JSON body.

Configure `Sender` with an approved sender ID of up to 11 characters.
`SmsMessage.From` can override it per message. For Nigerian traffic, set
`UseCase` to `transactional` or `promotional` as appropriate.
See the [Arkesel API documentation](https://developers.arkesel.com/) for details.

## seven.io

```csharp
.UseSevenIo("seven", o =>
{
    o.ApiKey = configuration["SevenIo:ApiKey"];
    o.From = "MyApp";
})
```

For configuration-based registration, set `Type` to `SevenIo` and supply
`ApiKey` and `From`. A message can override the configured sender through
`SmsMessage.From`.

SMSBridge sends a form-encoded POST to the SMS endpoint and authenticates
with the `X-Api-Key` header. Response code `100` means the gateway accepted the
message for sending. This plain-text response provides no message ID.
See the [seven.io SMS API](https://docs.seven.io/en/rest-api/endpoints/sms).

## Textmagic

```csharp
.UseTextmagic("textmagic", o =>
{
    o.Username = configuration["Textmagic:Username"];
    o.ApiKey = configuration["Textmagic:ApiKey"];
    o.From = "MyApp";
})
```

For configuration-based registration, set `Type` to `Textmagic` and supply
`Username`, `ApiKey` and `From`. Use a Textmagic REST API V2 key and a sender
ID or number available to your account. A message can override the configured
sender through `SmsMessage.From`.

SMSBridge sends a JSON POST to the V2 messages endpoint and authenticates with
the `X-TM-Username` and `X-TM-Key` headers. A single-message response supplies
the message ID in `SmsSendResult.ProviderMessageId`.
See the [Textmagic API reference](https://docs.textmagic.com/) for details.

## Esendex

```csharp
.UseEsendex("esendex", o =>
{
    o.Username = configuration["Esendex:Username"];
    o.Password = configuration["Esendex:Password"];
    o.AccountReference = "EX0000000";
    o.From = "MyApp"; // Optional
})
```

For configuration-based registration, set `Type` to `Esendex` and supply
`Username`, `Password` and `AccountReference`. Use the Esendex API password.
Set `From` for a configured sender or use `SmsMessage.From` to override it for
one message. If both are omitted, Esendex uses the account’s default.

SMSBridge sends XML to the Message Dispatcher with HTTP Basic authentication
and asks Esendex to detect the character set. A single-message acknowledgement
provides the message header ID in `SmsSendResult.ProviderMessageId`.
See the [Esendex Message Dispatcher documentation](https://developers.esendex.com/api-reference/#messagedispatcher).

## LINK Mobility (Common Platform)

```csharp
.UseLinkMobility("link", o =>
{
    o.Username = configuration["LinkMobility:Username"];
    o.Password = configuration["LinkMobility:Password"];
    o.PlatformId = "your-platform-id";
    o.PlatformPartnerId = "your-partner-id";
    o.From = "MyApp";
    o.BaseUrl = "https://eu.linkmobility.io"; // Use the gateway assigned to your account
})
```

For configuration-based registration, set `Type` to `LinkMobility` and provide
the same settings. Set `BaseUrl` to the HTTPS gateway origin, for example
`https://eu.linkmobility.io`. Without an override, SMSBridge uses the legacy
gateway `https://wsx.sp247.net`.

This integration uses Common Platform Basic authentication and submits one
outbound SMS per request to `/sms/send`. Pass the recipient in international
format with a leading plus sign. A message can override the configured sender
through `SmsMessage.From`. Use a leading plus sign for a mobile number sender.
Code `1005` means the gateway queued the message and supplies a message ID.
See the [Common Platform outbound SMS guide](https://docs.linkmobility.com/api/documents/file/SMS_REST_API_MT_DLR-2.8.pdf).

## Exotel

```csharp
.UseExotel("exotel", o =>
{
    o.AccountSid = configuration["Exotel:AccountSid"];
    o.ApiKey = configuration["Exotel:ApiKey"];
    o.AuthToken = configuration["Exotel:AuthToken"];
    o.From = "EXOTEL"; // Use your approved sender ID or ExoPhone
    o.Region = ExotelRegion.Mumbai;
    o.DltEntityId = configuration["Exotel:DltEntityId"];
    o.DltTemplateId = configuration["Exotel:DltTemplateId"];
})
```

For configuration-based registration, set `Type` to `Exotel` and supply the
same settings. Choose the region assigned to your Exotel account. `Singapore`
is the default, and `Mumbai` selects the India hostname.

SMSBridge sends the Account SID in the path and the API key and token in the
Basic authentication header. Use `SmsMessage.From` to override the configured
sender. For Indian recipients, use the approved sender and configure
`DltEntityId` and the applicable `DltTemplateId` according to your account's
requirements. See the [Exotel Send SMS reference](https://developer.exotel.com/docs/sms-api/api-reference/send-sms).

## XCall

```csharp
.UseXCall("xcall", o =>
{
    o.AuthToken = configuration["XCall:AuthToken"];
    o.From = "MyApp";
});
```

For configuration-based registration, set `Type` to `XCall` and supply
`AuthToken` and `From`. Use the token generated under Settings → API Credentials
in XCall, without the `Basic` prefix. Use an XCall sender ID of 3–11 characters
if alphanumeric, or 3–14 digits if numeric. A message-level `From` can override
the configured sender.

Supply the recipient in international E.164 format. SMSBridge sends one
recipient per request using the digits-only format shown in the XCall examples.
XCall's `PENDING` status means the message has been queued. See the
[XCall SMS API reference](https://xcall.com.ng/api_documentation.php).

## Jusibe

```csharp
.UseJusibe("jusibe", o =>
{
    o.PublicKey = configuration["Jusibe:PublicKey"];
    o.AccessToken = configuration["Jusibe:AccessToken"];
    o.From = "MyApp";
});
```

For configuration-based registration, set `Type` to `Jusibe` and supply
`PublicKey`, `AccessToken` and `From`. Jusibe serves Nigerian mobile networks.
Use a sender ID of up to 11 alphanumeric characters with at least one letter.
A message-level `From` can override the configured sender.

SMSBridge converts a Nigerian E.164 number such as `+2348012345678` to the
local format `08012345678`. It sends one SMS per request using URL-encoded
form data, as used by the [PHP client linked in the Jusibe docs](https://github.com/unicodeveloper/jusibe-php-lib/blob/master/src/Jusibe.php#L96-L115).
The send response provides the message ID. See the [Jusibe API reference](https://jusibe.com/docs).

## Mesaj

```csharp
.UseMesaj("mesaj", o =>
{
    o.ApiKey = configuration["Mesaj:ApiKey"];
    o.From = "MyApp";
    o.MessageType = MesajMessageType.Transactional;
});
```

For configuration-based registration, set `Type` to `Mesaj` and supply
`ApiKey`, `From` and `MessageType`. Choose `Transactional` for service messages
or `Promotional` for marketing. Use a sender ID approved on the target network.

SMSBridge submits one recipient through Mesaj's bulk endpoint using the
request schema published by the API host. It reads the per-recipient status
or the accepted and rejected counts where returned. An accepted submission
can still be awaiting delivery.
[Live API reference](https://api.mesaj.cloud:25274/client-docs#/CLIENT) ·
[Developer overview](https://www.mesaj.cloud/docs.html)

## Voicebip

```csharp
.UseVoicebip("voicebip", o =>
{
    o.ApiKey = configuration["Voicebip:ApiKey"];
    o.AgentId = configuration["Voicebip:AgentId"];
    o.From = configuration["Voicebip:From"];
});
```

For configuration-based registration, set `Type` to `Voicebip` and supply
`ApiKey`, `AgentId` and `From`. Provision a Voicebip mobile virtual number
with the `sms` channel and assign it to the agent. Use that number as `From`
in E.164 format. A message-level `From` can select another SMS-enabled
number provisioned for the agent. Pass the recipient in E.164 format.
[Sender provisioning](https://docs.voicebip.com/guides/phone-numbers)

Use a `pk_test_` key, a sandbox agent and an SMS-enabled sandbox sender
from the `+234800000xxxx` test pool to simulate SMS delivery. Sandbox
sends use the same URL as production and incur no Voicebip charges. If
testing with SMSBridge failover enabled, configure the fallback for testing too.
[Sandbox mode](https://docs.voicebip.com/reference/sandbox-mode)

Voicebip returns a `queued` status when it accepts an SMS for dispatch.
The returned message ID identifies the submission.
[Send a message](https://docs.voicebip.com/api/messages/send-message)

## KudiSMS (Corporate SMS)

```csharp
.UseKudiSms("kudisms", o =>
{
    o.ApiKey = configuration["KudiSms:ApiKey"];
    o.From = configuration["KudiSms:From"];
});
```

For configuration-based registration, set `Type` to `KudiSms` and supply
`ApiKey` and `From`. Use a KudiSMS-approved corporate sender ID for
transactional alerts and notifications. A message-level `From` can
select another approved corporate sender.

Provide one recipient in international format, such as `+2348012345678`.
SMSBridge sends the digits and credentials in an HTTPS multipart form
to the corporate endpoint. A successful acknowledgement includes the
recipient and provider message ID.
[Corporate SMS reference](https://www.kudisms.net/docs/sms/#send-corporate-sms) ·
[Official Postman collection](https://documenter.getpostman.com/view/44181644/2sB2cd3HUd)

## Sendexa

```csharp
.UseSendexa("sendexa", o =>
{
    o.AuthToken = configuration["Sendexa:AuthToken"];
    o.From = configuration["Sendexa:From"];
});
```

Use `UseSendexa("sendexa", configure)` or set `Type` to `Sendexa` in
configuration. Set `AuthToken` to the encoded token from the dashboard
without the `Basic` prefix. Set `From` to an approved sender ID.
[Sendexa send API](https://docs.sendexa.co/docs/sms/send)

## eSMS Africa

```csharp
.UseEsmsAfrica("esms", o =>
{
    o.ApiKey = configuration["EsmsAfrica:ApiKey"];
    o.From = configuration["EsmsAfrica:From"];
});
```

Use `UseEsmsAfrica("esms", configure)` or set `Type` to `EsmsAfrica`.
Supply `ApiKey` and, where the destination requires it, an approved
`From` sender ID. The recipient uses E.164 with its leading plus.
eSMS Africa simulates delivery with an `esms_test_` key. If testing
with SMSBridge failover, configure the fallback for testing too.
[eSMS Africa send API](https://docs.esmsafrica.io/docs/api-reference/sms/send)

## Celcom Africa

```csharp
.UseCelcomAfrica("celcom", o =>
{
    o.ApiKey = configuration["CelcomAfrica:ApiKey"];
    o.PartnerId = configuration["CelcomAfrica:PartnerId"];
    o.From = configuration["CelcomAfrica:From"];
});
```

Use `UseCelcomAfrica("celcom", configure)` or set `Type` to
`CelcomAfrica`. Supply the dashboard `ApiKey` and `PartnerId`, and
set `From` to the registered sender ID or shortcode.
[Celcom Africa developer reference](https://www.celcomafrica.com/developers)

## NextSMS

```csharp
.UseNextSms("nextsms", o =>
{
    o.ApiToken = configuration["NextSms:ApiToken"];
    o.From = configuration["NextSms:From"];
});
```

Use `UseNextSms("nextsms", configure)` or set `Type` to `NextSms`.
Set `ApiToken` to your v2 API token and `From` to the approved,
case-sensitive sender ID. SMSBridge preserves the full send reference
for tracking delivery.
[NextSMS v2 reference](https://www.nextsms.co.tz/api-docs)

## WinSMS

```csharp
.UseWinSms("winsms", o =>
{
    o.ApiKey = configuration["WinSms:ApiKey"];
    o.MaxSegments = 2;
});
```

Use `UseWinSms("winsms", configure)` or set `Type` to `WinSms`.
Supply the account `ApiKey`. Set `MaxSegments` from 1 to 6 if you
want to allow multipart messages. The default is 1. WinSMS uses the
account's sender, so leave the message's `From` unset.
[WinSMS REST reference](https://www.winsms.co.za/api/restdocs/)
