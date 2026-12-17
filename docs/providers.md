---
title: Providers
layout: default
---

## Find a provider

{% include provider-directory.html %}

## Configure a provider

SMSBridge sends one outbound text message per call to `ISmsClient.SendAsync`. Use E.164 for
`SmsMessage.To`, for example `+447700900001`. Each adapter formats the number for its gateway
as shown in the setup sections below. Use a sender approved for your account and destination.

For configuration-based registration, set the documented `Type` and put the settings shown
under `SmsBridge:Providers:<name>`. For fluent registration, chain the matching
`Use…` call from `AddSmsBridge`. In both cases `<name>` is the name your app uses for
[routing](switching-providers.html). Store credentials in a [secret store](getting-started.html).

See [webhook support](webhooks.html#supported-webhook-providers) for the gateways that
have verified delivery callbacks in SMSBridge. Any callback options on a send are specific to
the provider.

## Twilio

{% include provider-availability.html id="twilio" %}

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

Set `Type` to `Twilio`.
Required settings are `AccountSid`, `AuthToken`, `From`.
Choose an SMS-enabled Twilio sender number. The recipient keeps its leading plus sign.
[Official API reference](https://www.twilio.com/docs/messaging/api/message-resource)

## Vonage

{% include provider-availability.html id="vonage" %}

```csharp
.UseVonage("vonage", o =>
{
    o.ApiKey    = "xxxxxxxx";
    o.ApiSecret = "xxxxxxxx";
    o.From      = "MyApp";
})
```

Uses the Vonage SMS API v1 directly. No official Vonage SDK dependency.

Set `Type` to `Vonage`.
Required settings are `ApiKey`, `ApiSecret`, `From`.
Use a permitted sender number or alphanumeric sender ID for the destination. The SDK passes the recipient through unchanged.
[Official API reference](https://developer.vonage.com/en/api/sms)

## Sinch

{% include provider-availability.html id="sinch" %}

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

Set `Type` to `Sinch`.
Required settings are `ServicePlanId`, `ApiToken`, `From`.
Use a provisioned number, shortcode or approved sender ID. Set the regional SMS API `BaseUrl` for your service plan if needed. The SDK passes the recipient through unchanged.
[Official API reference](https://developers.sinch.com/docs/sms/api-reference)

## Plivo

{% include provider-availability.html id="plivo" %}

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

Set `Type` to `Plivo`.
Required settings are `AuthId`, `AuthToken`, `From`.
Use a Plivo number or a sender approved for the destination. The recipient keeps its leading plus sign.
[Official API reference](https://www.plivo.com/docs/messaging/api/messages)

## Telnyx

{% include provider-availability.html id="telnyx" %}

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

Set `Type` to `Telnyx`.
Required settings are `ApiKey`, `From`.
Use an SMS-enabled sender associated with a Messaging Profile. The recipient keeps its leading plus sign.
[Official API reference](https://developers.telnyx.com/api-reference/messages/send-a-message)

## MessageBird

{% include provider-availability.html id="messagebird" %}

```csharp
.UseMessageBird("messagebird", o =>
{
    o.AccessKey = "live_xxxxxxxx";
    o.From      = "MyApp";
})
```

Uses the MessageBird SMS API directly with `AccessKey` authentication. SMSBridge
submits URL-encoded message fields and requests automatic GSM/Unicode data coding.

Set `Type` to `MessageBird`.
Required settings are `AccessKey`, `From`.
Use a permitted originator, such as a sender ID or number. The SDK sends the recipient as international digits without the plus sign.
[Official API reference](https://developers.messagebird.com/api/sms-messaging/)

## AWS SNS

{% include provider-availability.html id="aws-sns" %}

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

Set `Type` to `AwsSns`.
Required settings are `AccessKeyId`, `SecretAccessKey`, `Region`.
The recipient keeps its leading plus sign. Use an optional alphanumeric `SenderId` where the destination supports it.
[Official API reference](https://docs.aws.amazon.com/sns/latest/api/API_Publish.html)

## Infobip

{% include provider-availability.html id="infobip" %}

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

Set `Type` to `Infobip`.
Required settings are `ApiKey`, `BaseUrl`, `From`.
Use a sender approved for your account and destination. The SDK sends the recipient as international digits without the plus sign.
[Official API reference](https://www.infobip.com/docs/api/sms-api)

## Termii

{% include provider-availability.html id="termii" %}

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

Set `Type` to `Termii`.
Required settings are `ApiKey`, `From`.
Use a Termii-approved sender ID and the base URL from your account. The SDK passes the recipient through unchanged.
[Official API reference](https://developer.termii.com/)

## SmartSMSSolutions

{% include provider-availability.html id="smartsmssolutions" %}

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

Set `Type` to `SmartSms`.
Required settings are `Token`, `From`.
Use an approved sender ID for the target route. The SDK passes the recipient through unchanged.
[Official API reference](https://developer.smartsmssolutions.com/)

## Unifonic

{% include provider-availability.html id="unifonic" %}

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

Set `Type` to `Unifonic`.
Required settings are `AppSid`, `From`.
Use an approved sender ID.
[Official API reference](https://docs.unifonic.com/articles/products-documentation/sms-03-sending-api/)

## Africa's Talking

{% include provider-availability.html id="africas-talking" %}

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

Set `Type` to `AfricasTalking`.
Required settings are `Username`, `ApiKey`.
Use an approved sender ID or shortcode when the destination requires one. The recipient keeps its leading plus sign.
[Official Africa's Talking SMS source and reference](https://github.com/AfricasTalkingLtd/africastalking-php#sms)

## Arkesel (SMS V2)

{% include provider-availability.html id="arkesel-sms-v2" %}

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

Set `Type` to `Arkesel`.
Required settings are `ApiKey`, `Sender`.
The SDK sends the recipient as international digits without the plus sign.

## seven.io

{% include provider-availability.html id="sevenio" %}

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

The SDK passes the recipient through unchanged.

## Textmagic

{% include provider-availability.html id="textmagic" %}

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

The SDK passes the recipient through unchanged.

## Esendex

{% include provider-availability.html id="esendex" %}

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

The SDK passes the recipient through unchanged.

## LINK Mobility (Common Platform)

{% include provider-availability.html id="link-mobility-common-platform" %}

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

Required settings are `Username`, `Password`, `PlatformId`, `PlatformPartnerId`, `From`.

## Exotel

{% include provider-availability.html id="exotel" %}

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

Required settings are `AccountSid`, `ApiKey`, `AuthToken`, `From`.
The SDK passes the recipient through unchanged.

## XCall

{% include provider-availability.html id="xcall" %}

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

{% include provider-availability.html id="jusibe" %}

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

{% include provider-availability.html id="mesaj" %}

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

The SDK sends the recipient as international digits without the plus sign.

## Voicebip

{% include provider-availability.html id="voicebip" %}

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

{% include provider-availability.html id="kudisms-corporate-sms" %}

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

{% include provider-availability.html id="sendexa" %}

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

The recipient keeps its leading plus sign.

## eSMS Africa

{% include provider-availability.html id="esms-africa" %}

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

{% include provider-availability.html id="celcom-africa" %}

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

The SDK sends the recipient as international digits without the plus sign.

## NextSMS

{% include provider-availability.html id="nextsms" %}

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

The SDK sends the recipient as international digits without the plus sign.

## WinSMS

{% include provider-availability.html id="winsms" %}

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

The SDK sends the recipient as international digits without the plus sign.

## Beem

{% include provider-availability.html id="beem" %}

```csharp
.UseBeem("beem", o =>
{
    o.ApiKey = configuration["Beem:ApiKey"];
    o.SecretKey = configuration["Beem:SecretKey"];
    o.SenderId = "MyApp"; // Use your approved Beem sender ID
})
```

For configuration-based registration, set `Type` to `Beem` and supply the same
settings. Generate the API key and secret under **SMS → API Setup**. Use the exact
active Sender ID shown in the Beem dashboard. Beem's former default sender `INFO`
is deactivated. Set `SmsMessage.From` to use another active sender for a single send.

SMSBridge sends one recipient through the SMS REST API with Basic authentication.
Pass the recipient in E.164 format. The SDK removes the leading plus sign for Beem.
A successful submission returns Beem's `request_id` as `ProviderMessageId`. To check
delivery, use that ID and the destination with Beem's delivery report API. Beem
recommends waiting at least five minutes before checking.

[Send SMS](https://docs.beem.africa/api-reference/send-sms) ·
[Sender ID registration](https://docs.beem.africa/guides/sms/sender-id) ·
[Delivery reports](https://docs.beem.africa/guides/sms/delivery-reports)

## Textbelt

{% include provider-availability.html id="textbelt" %}

```csharp
.UseTextbelt("textbelt", o =>
{
    o.ApiKey = "your-api-key";
    o.Sender = "MyApp"; // optional business identification
})
```

Set `Type` to `Textbelt`. The only required provider setting is `ApiKey`.
For configuration-based registration:

```json
{
  "SmsBridge": {
    "DefaultProvider": "textbelt",
    "Providers": {
      "textbelt": { "Type": "Textbelt", "Sender": "MyApp" }
    }
  }
}
```

Supply the API key through user secrets or the
`SmsBridge__Providers__textbelt__ApiKey` environment variable; do not commit credentials.
Register using `AddSmsBridge(builder.Configuration.GetSection("SmsBridge"))`.
Use an E.164 recipient and a message identifying your business. The optional
`Sender` setting (or per-message `SmsMessage.From`) is regulatory business
identification, not a guaranteed displayed originator number or name. If omitted,
Textbelt uses the account-wide sender name.

The adapter uses HTTPS JSON POST to `https://textbelt.com/text`, including
`phone`, `message`, `key` and optional `sender`. A valid successful result
with `textId` is mapped to `Accepted`, not handset delivery. Documented
quota and incomplete-request rejections have safe SDK error descriptions;
other raw provider errors are deliberately not exposed to diagnostics.
The SDK preserves uncertain outcomes rather than automatically resending
after a potentially accepted request.

Textbelt documents a `_test` suffix for validating a key without deducting quota.
Such a response is a test, not evidence of real delivery. The SDK sends the
configured key unchanged. Status lookups, quota lookups, OTP endpoints and
inbound reply webhooks are outside this outbound adapter's scope.
Use [Textbelt's delivery status endpoint](https://docs.textbelt.com/other-api-endpoints)
for delivery checks. Follow Textbelt's business identification and opt-out
requirements.

[Official API reference](https://docs.textbelt.com/)

## Wigal FROG

{% include provider-availability.html id="wigal-frog" %}

```csharp
.UseWigalFrog("wigal-frog", o =>
{
    o.ApiKey = "your-api-key";
    o.Username = "your-username";
    o.SenderId = "MyApp"; // approved sender ID
})
```

Set `Type` to `WigalFrog`. All three settings are required.
For configuration-based registration:

```json
{
  "SmsBridge": {
    "DefaultProvider": "wigal-frog",
    "Providers": {
      "wigal-frog": { "Type": "WigalFrog", "SenderId": "MyApp" }
    }
  }
}
```

Supply `SmsBridge__Providers__wigal-frog__ApiKey` and
`SmsBridge__Providers__wigal-frog__Username` through a secret store or
environment variables. Use the same `AddSmsBridge(builder.Configuration.GetSection("SmsBridge"))`
registration as the quick start. The adapter sends one general text message
to the V3 HTTPS endpoint using the documented `API-KEY` and `USERNAME` headers.
An approved sender is required; `SmsMessage.From` can override the configured sender
when that sender is also approved for the account.

The general-send examples use Ghana national telephone numbers. This initial adapter
supports ten-digit Ghana national numbers and Ghana international numbers
(`+233` or `233` followed by nine digits), converting them to national format.
Other destination formats are rejected locally rather than assuming undocumented
international routing. Unicode transport is JSON; provider-specific Unicode, segmentation
and length limits are not specified in the reviewed send reference.

SMSBridge creates a unique opaque `msgid` for each attempted send, independent of
recipient and message content. FROG's successful response indicates queuing, not
handset delivery, and does not issue a new identifier. SMSBridge returns the submitted
reference as `ProviderMessageId` on success and ambiguous outcomes, so callers can
reconcile through FROG's history or callbacks. A reference on a failed ambiguous
result is not proof of acceptance. Automatic failover is suppressed for uncertain
outcomes to prevent duplicate delivery. Known rejections map to safe descriptions
instead of exposing arbitrary vendor error text.

The adapter uses `smstype: text`; personalised bulk sends, OTPs, history and
callback processing are outside this adapter's scope. Consult the provider's
account-specific limits and sandbox before production use.

[Official send reference](https://frogdocs.wigal.com.gh/send_general.html) |
[API credential setup](https://frogdocs.wigal.com.gh/requestapi.html) |
[History](https://frogdocs.wigal.com.gh/history.html) |
[Delivery callback reference](https://frogdocs.wigal.com.gh/callback.html)

## mNotify

{% include provider-availability.html id="mnotify" %}

```csharp
.UseMNotify("mnotify", o =>
{
    o.ApiKey = "your-api-key";
    o.Sender = "MyApp"; // approved sender, at most 11 characters
})
```

Set `Type` to `MNotify`. Both `ApiKey` and `Sender` are required.

```json
{
  "SmsBridge": {
    "DefaultProvider": "mnotify",
    "Providers": {
      "mnotify": { "Type": "MNotify", "Sender": "MyApp" }
    }
  }
}
```

Supply `SmsBridge__Providers__mnotify__ApiKey` through a secret store or
environment variables. Register using `AddSmsBridge(builder.Configuration.GetSection("SmsBridge"))`.
An approved sender of at most 11 characters is required; `SmsMessage.From` can override it
when that sender is also approved.

The adapter uses BMS v2 Quick Bulk SMS with one recipient, HTTPS POST to
`https://api.mnotify.com/api/sms/quick`, a URL-encoded `key` query parameter,
and JSON `recipient`, `sender`, `message`, `is_schedule: false`, and empty
`schedule_date`. Ghana international numbers are converted to the national
format used in the official request examples. Other numbers are passed unchanged;
their format and account-specific routing eligibility must be verified with mNotify.
The current quick-send reference restricts destinations to Ghana, Senegal,
Côte d'Ivoire and the account's own country. Other international destinations
require approved templates and are not supported by this adapter.

mNotify returns a campaign reference in `summary._id`; SMSBridge exposes that as
`ProviderMessageId` for a one-recipient accepted send. The mapper checks the
documented success code and recipient counts, rather than assuming the presence
of an ID means success. A dropped or rejected recipient is a failed send.
Unknown or contradictory responses are treated as ambiguous, and a valid campaign
reference is preserved on those failures for reconciliation. A reference on a failed
result is not evidence of acceptance. Explicit error envelopes without conflicting
campaign or success evidence are treated as rejections. Unknown provider codes are
not assumed retryable; short numeric error codes may be retained without assigning
unverified meanings. HTTP 429, 408 and server errors are transient but treated as
potentially accepted; automatic failover is suppressed to avoid duplicate delivery.
The campaign reference can be used in mNotify's campaign delivery report;
it does not establish handset delivery and is not the per-recipient report ID.

**Credential safety:** mNotify requires query-string authentication. The adapter
disables redirects and removes HTTP client factory loggers for its named client.
Do not disable .NET's default URI redaction or configure custom diagnostics,
proxies or tracing exporters to record full URLs or request bodies.

This integration covers immediate general SMS, not OTP, scheduled sends,
contact groups, international templates or delivery report APIs. The published
reference documents special requirements for OTP senders. Use mNotify's
documentation for account-specific restrictions and confirm live behaviour
before relying on delivery in production.

[Official BMS v2 API reference](https://readthedocs.mnotify.com/)

## Bandwidth

{% include provider-availability.html id="bandwidth" %}

The adapter uses OAuth 2.0 client credentials. Create API credentials with
Messaging access in the Bandwidth App and use your 7-digit account ID.
Legacy API usernames/passwords were retired on December 2, 2026. Replace the
unreleased adapter's `Username`/`Password` settings with `ClientId`/`ClientSecret`;
legacy credentials cannot be reused as OAuth credentials. See the
[contract verification evidence]({% link bandwidth-contract-verification.md %}).

```csharp
.UseBandwidth("bandwidth", o =>
{
    o.AccountId = "your-7-digit-account-id";
    o.ClientId = "your-client-id";
    o.ClientSecret = "your-client-secret";
    o.ApplicationId = "your-messaging-application-id";
    o.From = "+15551113333";
})
```

Set `Type` to `Bandwidth`. All five settings are required.
Use an SMS-enabled Bandwidth telephone number associated with the configured
messaging application. Supply credentials through a secret store or
`SmsBridge__Providers__bandwidth__ClientId` and
`SmsBridge__Providers__bandwidth__ClientSecret` environment variables.

For configuration-based registration:

```json
{
  "SmsBridge": {
    "DefaultProvider": "bandwidth",
    "Providers": {
      "bandwidth": {
        "Type": "Bandwidth",
        "AccountId": "your-7-digit-account-id",
        "ClientId": "your-client-id",
        "ClientSecret": "your-client-secret",
        "ApplicationId": "your-messaging-application-id",
        "From": "+15551113333"
      }
    }
  }
}
```

Register with `AddSmsBridge(builder.Configuration.GetSection("SmsBridge"))`.
The adapter uses Messaging V2 HTTPS POST at
`https://messaging.bandwidth.com/api/v2/users/{accountId}/messages`, OAuth Bearer
authentication and a JSON payload containing `from`, a one-element `to` array,
`text` and `applicationId`. Both telephone numbers must use E.164 format.
`SmsMessage.From` can override the configured sender; the replacement must
also be associated with the application. SMS text is limited to 2,048 characters.

Token acquisition uses `POST https://api.bandwidth.com/api/v1/oauth2/token`,
Basic authentication with `ClientId:ClientSecret`, and form-encoded
`grant_type=client_credentials`. Tokens are cached separately per registered
provider and renewed 10 seconds before expiry; concurrent sends share token
acquisition. Both HTTP clients disable redirects and redact logged headers.
Tokens, client secrets and response bodies are excluded from diagnostics.

Transient token acquisition failures occur before SMS submission and can safely
fail over when configured. Invalid credentials fail without automatic failover.
A messaging HTTP 401 invalidates the cached token for the next call; the current
SMS submission is never automatically replayed.

A documented HTTP 202 response with a non-empty `id` is mapped to
`SmsDeliveryStatus.Accepted`. Acceptance is not handset delivery. Unexpected
successful responses are ambiguous. The adapter treats every HTTP 429 as
transient and potentially accepted, suppressing automatic failover even for
malformed or intermediary responses. This is a conservative adapter policy:
Bandwidth's current error guide says its own HTTP 4xx/5xx errors do not send
messages. Timeouts and server errors also preserve the shared ambiguous-send policy.
Error descriptions are normalised from HTTP statuses, not copied from raw
provider payloads that can contain telephone numbers or message content.

This adapter covers immediate outbound SMS only. MMS, callback handling,
message history, priority and expiry settings are outside its initial scope.
Account provisioning, number registration and live delivery must be verified
with Bandwidth before production use.

[Pinned Bandwidth SDK OpenAPI specification](https://github.com/Bandwidth/csharp-sdk/blob/e72dda62cdf57701b833b239c2ba5cd093237626/bandwidth.json) |
[Current Messaging OpenAPI](https://dev.bandwidth.com/spec/messaging.yml) |
[Credential management](https://dev.bandwidth.com/docs/account/credentials/management/)


## ClickSend

{% include provider-availability.html id="clicksend" %}

```csharp
.UseClickSend("clicksend", o =>
{
    o.Username = "your-api-username";
    o.ApiKey = "your-api-key";
    o.From = "MyApp";
})
```

For configuration registration, set provider `Type` to `ClickSend` and supply
`Username`, `ApiKey`, and `From`. Load secrets from environment variables such as
`SmsBridge__Providers__clicksend__ApiKey` or a secret store.

The adapter sends one immediate SMS to an E.164 recipient through REST v3 with
Basic authentication (username and API key). `SmsMessage.From` overrides the
configured sender. Use an approved sender for the destination; account/global
sending restrictions still apply. ClickSend performs message segmentation.
Only HTTP 200 with top-level `SUCCESS`, exactly one matching recipient result,
per-message `SUCCESS`, and a string message ID establishes acceptance, not delivery.
Per-message rejection is checked even when HTTP succeeds. Unknown/malformed or
contradictory results remain ambiguous. HTTP 429 and `THROTTLED` suppress automatic
failover conservatively. Redirects are disabled and logged headers are redacted.
No live send was performed. Scheduling, contact lists, MMS and delivery callbacks
are outside this adapter's scope. See [verified contract]({% link clicksend-contract-verification.md %}).

## BulkSMS

{% include provider-availability.html id="bulksms" %}

```csharp
.UseBulkSms("bulksms", o =>
{
    o.TokenId = "your-api-token-id";
    o.TokenSecret = "your-api-token-secret";
    o.From = "MyApp"; // Optional; omit to use account sender settings.
})
```

For configuration registration set `Type` to `BulkSms` and supply `TokenId`,
`TokenSecret` and optional `From`. Store token secrets in a secret store or
`SmsBridge__Providers__bulksms__TokenSecret`, not committed configuration.

The adapter sends a single E.164 recipient to HTTPS JSON `POST /v1/messages`
with API-token Basic authentication (`TokenId:TokenSecret`). Legacy account
username/password authentication is not supported. `auto-unicode=true` preserves
non-GSM content. `SmsMessage.From` overrides the optional configured sender.
Only HTTP 201 with exactly one matching recipient, a message ID and
`status.type = ACCEPTED` proves submission acceptance, not handset delivery.
Malformed/contradictory success, timeouts, server errors and HTTP 429 retain an
ambiguous outcome and suppress automatic failover. HTTP errors use safe fixed
messages rather than raw provider descriptions. Automatic redirects are disabled
and HTTP header values are redacted. No live SMS or credentials were used.

Official [OpenAPI 1.1.0](https://www.bulksms.com/developer/json/v1/openapi.yaml),
reviewed December 3, 2026; SHA-256
`c5ca31faba532cd255c304e8bca64f32983357edf4fbaca12aa8b860864d780a`.
The mutable URL is identified by this byte hash, not an invented revision.
Reviewed `POST /messages`, `SubmissionEntry`, `Message` and `basicAuth`.
Batch submission, scheduling, inbound SMS, callbacks and retry deduplication are
outside this initial adapter. Account provisioning and live compatibility remain
unverified.

## CEQUENS

{% include provider-availability.html id="cequens" %}

```csharp
.UseCequens("cequens", o =>
{
    o.ApiToken = "your-bearer-access-token";
    o.From = "ApprovedSender";
})
```

For configuration registration, set `Type` to `Cequens`, `ApiToken` and `From`.
Use a secret store or `SmsBridge__Providers__cequens__ApiToken` instead of
committing credentials. Supply an existing valid access token; token issuance
and renewal are managed by the caller. Send one E.164 recipient per call;
`SmsMessage.From` overrides the approved sender. Non-ASCII content uses the
API's `unicode` message type. SmsBridge locally checks only that the body is
nonblank; the CEQUENS API enforces its message-length and segment limits.

This adapter uses `POST https://apis.cequens.com/sms/v1/messages` and the
current Developer Hub's `replyCode` / `data.SentSMSIDs[].SMSId` response,
not issue #19's unverified `messageId/status` example. Acceptance requires
HTTP 200, numeric `replyCode: 0`, exactly one nonblank SMS ID, an empty
`InvalidRecipients` string and no error envelope. Acceptance is not delivery.
Contradictory or malformed success responses, 429, timeouts and server errors
suppress automatic failover. Errors use fixed safe descriptions, not raw payloads.
HTTP redirects are disabled and all logged HTTP headers are redacted.

Official evidence reviewed December 3, 2026: [Sending SMS](https://developer.cequens.com/reference/sending-sms)
(and its embedded OpenAPI 3.1 document, API version `2`). The `.md` snapshot
SHA-256 is `f1f80fbaec0af5394fb2fa128b376ba5e94929c9f4abb8602e55fb9b1fe1cb2f`;
it reports `updatedAt: 2025-06-12T22:40:58.000Z`. This is a mutable published
reference, not a pinned source commit. Some support articles show another
endpoint/body; this implementation follows the primary API reference instead.
No live credentials or SMS were used. Account provisioning, sender approval,
access-token lifetime and actual delivery remain unverified. Bulk sending,
scheduling, token acquisition and callbacks are outside this adapter's scope.

## CM.com

{% include provider-availability.html id="cmcom" %}

```csharp
.UseCmCom("cmcom", o =>
{
    o.ProductToken = "11111111-2222-3333-4444-555555555555";
    o.From = "MyApp";
})
```

Set configuration provider `Type` to `CmCom` and supply `ProductToken` and `From`.
Use a real hyphenated product token from a secret store or
`SmsBridge__Providers__cmcom__ProductToken`, not the fixture shown above.

This adapter uses the current recommended global endpoint
`https://gw.messaging.cm.com/v1.0/message` and `X-CM-PRODUCTTOKEN` header.
The issue's legacy body authentication is deprecated by current documentation.
One `msg` and one `to` are sent, with `allowedChannels: ["SMS"]` so account
channel routing cannot silently choose another channel. Supply an E.164 recipient;
the adapter converts its `+` prefix to CM.com's documented `00` format.
`SmsMessage.From` can override the sender. Use an account-approved sender.

Only matching per-message `Accepted` with zero operation/message error codes
establishes acceptance, not delivery. Each send generates a 32-character
correlation reference; `ProviderMessageId` contains this submitted reference,
**not a provider-assigned message ID**. Demo accounts may ignore references.
Known rejection results use safe descriptions; uncertain successes and all HTTP
429 suppress automatic failover. Redirects are disabled and logged headers redacted.
No live SMS was sent. Rich channels, bulk sends and webhooks are out of scope.
See [contract evidence]({% link cmcom-contract-verification.md %}).

## Taqnyat

{% include provider-availability.html id="taqnyat" %}

```csharp
.UseTaqnyat("taqnyat", o =>
{
    o.BearerToken = "your-api-bearer-token";
    o.From = "YourApprovedSender";
})
```

Configuration uses `Type = Taqnyat`, `BearerToken` and `From`. Store the token in
a secret store or `SmsBridge__Providers__taqnyat__BearerToken` environment variable.
The sender must be active in the Taqnyat account; `SmsMessage.From` can override it.
A leading `+` is removed from an international recipient; local numbers, `00`
prefixes, separators and multiple destinations are rejected. JSON POST to
`https://api.taqnyat.sa/v1/messages` sends `recipients`, `body` and `sender` with
Bearer authentication. Tokens are never put in the URL.

Only HTTP 201 plus numeric `statusCode = 201`, a nonblank string or integer `messageId`,
`totalCount = 1`, one matching accepted recipient and an empty rejected list
establish acceptance. The published string list syntax allows a trailing comma.
This is acceptance, not handset delivery. Missing/contradictory success,
timeouts, server errors and HTTP 429 stay ambiguous and suppress failover.
Provider descriptions are not copied to diagnostics. HTTP header values are
redacted and redirects disabled. No live SMS or real credentials were used.

Verified December 3, 2026 against the [official SMS guide](https://dev.taqnyat.sa/en/doc/sms/)
and [official OpenAPI 1.0.6 at revision 01ecb9eb1fc9eba20f6f6c5ec507a295a711558c](https://github.com/taqnyat/OpenAPI/blob/01ecb9eb1fc9eba20f6f6c5ec507a295a711558c/sms/v1/openapi.yaml).
OpenAPI SHA-256: `de6239445046d38277dcdcd621a99b53d70e5a7ea2fa42e30782eddcfb803773`.
The issue's `msgId` example is superseded by the official `messageId` contract.
Templates, scheduling, sender management and callbacks are outside this adapter;
account provisioning and live compatibility remain unverified.

## D7 Networks

{% include provider-availability.html id="d7-networks" %}

```csharp
.UseD7Networks("d7", o =>
{
    o.ApiToken = "your-bearer-api-token";
    o.From = "ApprovedSender";
})
```

For configuration registration use `Type: D7Networks`, `ApiToken` and `From`.
Keep the token in a secret store or `SmsBridge__Providers__d7__ApiToken`.
The caller manages token provisioning and renewal. One E.164 recipient is
submitted per call; `SmsMessage.From` can override the approved originator.
The adapter posts `messages` and `message_globals` to
`https://api.d7networks.com/messages/v1/send`, with channel `sms`, message type
`text` and documented `data_coding: auto` for GSM/Unicode selection.

HTTP 200 with `status: accepted` and a nonblank string `request_id`, without an
error/detail envelope, means request acceptance, not handset delivery.
The current reference does not document issue #20's `pending` as acceptance;
that shape remains ambiguous. Explicit `rejected` is a provider rejection.
Malformed/contradictory successes, 429, timeouts and server errors suppress
failover to avoid duplicates. Error diagnostics use safe fixed descriptions.
Registered HTTP headers are redacted and automatic redirects are disabled.

Evidence reviewed December 3, 2026: [Send SMS](https://d7networks.com/docs/sms/send-sms/)
(HTML snapshot SHA-256 `ff0eb81c96765d70dfbc0dcc6a068e675a4e05f16ef7c049ead675939fdf56d6`)
and [API overview](https://d7networks.com/docs/) (SHA-256
`1d69c4ed1c4cd0061b4b523cdc3b0ad8ea4ed7998d2e328f717a96b0507f3751`).
The [official Go SDK](https://github.com/d7networks/direct7-go-sdk/tree/2333f77a5a6937d7287b22afd283fb6b583c48b3)
revision `2333f77a5a6937d7287b22afd283fb6b583c48b3` corroborates the send
route, bearer authentication and globals envelope. Its message model exposes a
`unicode` field; this adapter follows the developer reference's explicit
`data_coding: auto` contract instead.
These hashes identify mutable published pages, not upstream commits. Optional
batching, scheduling, media and delivery callbacks are outside this adapter.
No live SMS or real credentials were used. Sender approval, account restrictions,
provisioning and delivery must be verified with the provider before production use.

## Kaleyra

{% include provider-availability.html id="kaleyra" %}

```csharp
.UseKaleyra("kaleyra", o =>
{
    o.Sid = "your-account-sid";
    o.ApiKey = "your-api-key";
    o.Region = KaleyraRegion.Europe;
    o.From = "MyApp";
    o.MessageType = "DEFAULT";
    o.CallbackProfileId = "your-configured-callback-profile";
})
```

Set configuration provider `Type` to `Kaleyra` with the same settings; `Region`
accepts `Singapore`, `Europe` or `NorthAmerica`. Load the API key from
`SmsBridge__Providers__kaleyra__ApiKey` or a secret store.

The adapter uses the selected account pod's `POST /v1/{sid}/sms`, API-key header
and JSON `to`, `sender`, `body`, `type`, `unicode: AUTO` and `callback_profile_id`.
This follows current documentation, which differs from issue #13's generic
`/messages` and `type: SMS` example. Use `OTP` or `DEFAULT`. India is not supported in this initial adapter. Approved senders, regional registration and a configured
callback profile are prerequisites. `SmsMessage.From` overrides the sender.

Recipients must be E.164 and text must contain 1–4000 characters. HTTP 200/202 is
accepted only with exactly one matching recipient, a string per-recipient
`message_id`, count one, a batch ID and an empty error object. The returned
per-recipient ID is the `ProviderMessageId`; acceptance is not delivery.
Known documented error codes use safe descriptions. Unknown/malformed success,
conflicting errors and all HTTP 429 retain conservative no-failover behavior.
Redirects are disabled and logged headers redacted. No live SMS was sent.

The portal contains conflicting wording about Indian template/body precedence.
The India pod and template-based messages are excluded until that behavior can
be confirmed with Kaleyra. No template fields or template variables are submitted. Scheduling,
flash, bulk messages and callback processing are out of scope. See
[contract evidence]({% link kaleyra-contract-verification.md %}).

## MSG91

{% include provider-availability.html id="msg91" %}

**Template SMS only:** this adapter does not send arbitrary final SMS text or
invoke the OTP product. Configure an approved SMS template with exactly one
variable (and any applicable DLT approval). The template controls fixed text
and sender; `SmsMessage.Body` supplies the one variable value. For example,
if the template is `Your reference is ##reference##`, set `BodyVariable` to
`reference` and send the reference value in `Body`. Variable names are case-sensitive.

```csharp
.UseMsg91("msg91", o =>
{
    o.AuthKey = "your-authkey";
    o.TemplateId = "your-sms-template-id";
    o.BodyVariable = "reference";
})
```

Configuration registration requires `Type: Msg91`, `AuthKey`, `TemplateId`
and `BodyVariable`. Store the key outside committed configuration, e.g.
`SmsBridge__Providers__msg91__AuthKey`. Variable names use ASCII letters,
digits and underscores, begin with a letter/underscore, and cannot be `mobiles`.
There is no guessed default variable. `SmsMessage.From` and nonempty `Metadata`
are rejected locally because sender overrides and extra variables are outside
this adapter's scope. Templates with additional required variables are unsupported.
Do not use an OTP template ID here.

The adapter posts JSON `template_id` and one `recipients` object to
`https://control.msg91.com/api/v5/flow`, with the `authkey` header. The E.164
recipient is converted to country-code digits in `mobiles`. HTTP 200 with
`type: success` and nonblank string `message`, without conflicting error fields,
is request acceptance; it does not establish delivery of the rendered template.
The current reference documents only that successful envelope. Other HTTP 200
bodies (including error-like shapes) remain ambiguous rather than assigning
invented rejection guarantees. HTTP 429, server errors and timeouts suppress
failover. Diagnostics never copy raw response messages. Headers are redacted
and redirects disabled on the registered client.

Official evidence reviewed December 3, 2026: [Send SMS](https://docs.msg91.com/sms/send-sms),
[Markdown export](https://docs.msg91.com/sms/send-sms.md), and
[OpenAPI export](https://docs.msg91.com/sms/send-sms.openapi.yml).
The Markdown reports update time `2026-10-29T10:24:24.252Z`; SHA-256
`fe89405df279ee6ee4f4dfcdb573a2d57b7b8a9c0385327220dba36588a76817`.
OpenAPI 3.0.3/export version 1.0.0 SHA-256:
`ea267955cfe7fec0ab84e44d259835c1d0b7f7dae74da9e5a0c2d5ab820397fc`.
These are mutable published snapshots, not upstream commits. The export marks
headers optional while the human reference requires authkey; the adapter always
supplies authentication. This current `template_id`/`recipients` API supersedes
the issue's older flat `flow_id`/sender sketch. No live SMS or real credentials
were used. Template approval, DLT restrictions, account access and actual
rendering/delivery remain unverified. Batch, scheduling, OTP and callbacks are out of scope.

## Route Mobile

{% include provider-availability.html id="route-mobile" %}

```csharp
.UseRouteMobile("routemobile", o =>
{
    o.Username = "your-sgn-username";
    o.Password = "your-sgn-password";
    o.From = "MyApp";
})
```

Configuration uses `Type = RouteMobile`, `Username`, `Password` and `From`.
Use a secret store or `SmsBridge__Providers__routemobile__Password` for credentials.
This adapter specifically targets the current **SGN JSON Bulk SMS** contract at
`https://api.rmlconnect.net/bulksms/jsonbulksms`, sending one `request` array item
with `username`, `password`, `source`, `destination`, `type`, `dlr` and `message`.
It does not implement the stale issue's routemobile.com URL or the separate NGN
JSON API (whose current authentication/response specification contains TODOs).
Credentials remain in the HTTPS JSON body, never in query parameters.

Recipients use international digits; a leading `+` is removed. Multiple/local/
`00`-prefixed recipients are rejected. Numeric sender IDs are limited to 18
characters, others to 11; `SmsMessage.From` can override the configured sender.
Plain ASCII uses GSM-compatible type 0; other content uses type 2 with UTF-16BE
hex encoding as described by the same SGN platform's secured-send documentation.
Delivery-report requests are disabled (`dlr = 0`); callbacks are outside scope.

Only HTTP 200 with one `response` item matching the destination, `status = 1701`
and a nonblank `messageid` establishes acceptance, not delivery. Known validation
errors use safe descriptions. The documented retry policy permits only 1709;
1710/1715 and HTTP 429/timeouts/server errors remain ambiguous and suppress
failover. Missing/malformed/contradictory success is ambiguous. Header values
are redacted and automatic redirects disabled; raw responses are not logged.

Reviewed December 3, 2026: [official SGN JSON specification](https://developer.rmlconnect.net/route-mobile-project/reference/sendjsonbulksms.md),
updated August 12, 2026, embedded OpenAPI version 1.0.0; SHA-256 of the retrieved
Markdown bytes `fd17ad63b18a16af34fa4c69d55726237484c034c6c458aac96413d44e00b99d`.
[Secured-send encoding and platform retry policy](https://developer.rmlconnect.net/route-mobile-project/reference/sendsmssecured.md)
were cross-checked; SHA-256 `8f94bec6ee2ff3fbef136afcb723d1acd34a8ecbc3f289357a53d6563b21e8a1`.
These mutable sources are identified by hashes, not invented
upstream revisions. No live SMS/credentials were used. SGN account provisioning,
region-specific sender rules and live API compatibility remain unverified.

## DIDWW

{% include provider-availability.html id="didww" %}

```csharp
.UseDidww("didww", o =>
{
    o.Username = "your-trunk-username";
    o.Password = "your-trunk-password";
    o.From = "+12025550100";
})
```

Configuration uses `Type = Didww`, `Username`, `Password` and `From`. Use the
credentials of a DIDWW HTTP OUT SMS trunk, not your DIDWW account login, and
load the password from a secret store or `SmsBridge__Providers__didww__Password`.
Set `From` to an SMS-enabled DID number that the trunk allows as a source
address; `SmsMessage.From` overrides the configured sender. If the trunk
restricts allowed IP addresses, include your server's outbound IPs.

The adapter posts one JSON:API `outbound_messages` object with `destination`,
`source` and `content` to `https://sms-out.didww.com/outbound_messages`, using
HTTP Basic authentication and `Content-Type: application/vnd.api+json` without
a charset (DIDWW rejects other media types with 415). Supply E.164 numbers; the
leading `+` is removed because DIDWW expects digits only.

A 2xx response with a nonblank string `data.id` is acceptance with that message
ID, not delivery. DIDWW checks the sender, destination rate and balance after
accepting the request and reports problems in status callbacks to the trunk's
Callback URL, which SMSBridge does not parse. Other 2xx bodies, HTTP 408, server
errors, timeouts and transport failures may have been accepted and suppress
failover; HTTP 429 is transient; other 4xx responses are non-transient. Error
messages never include the provider's response text. Logged header values are
redacted and automatic redirects are disabled on the registered client.

Reviewed November 30, 2026: the [DIDWW Outbound SMS API reference](https://doc.didww.com/sms/outbound-sms-api/outbound-sms-api-reference.html)
and [errors and status codes](https://doc.didww.com/sms/outbound-sms-api/outbound-sms-errors-and-status-codes.html).
On December 3, 2026 the adapter was checked against a real DIDWW HTTP OUT trunk:
sends to three countries were accepted with a message ID and arrived on the
test phones, and a wrong password returned a non-transient HTTP 401 failure.
Campaign IDs, bulk sending, regional endpoints and delivery callbacks are out
of scope.

## Semaphore

{% include provider-availability.html id="semaphore" %}

```csharp
.UseSemaphore("semaphore", o =>
{
    o.ApiKey = "your-semaphore-api-key";
    o.SenderName = "YourSender";
})
```

Configuration uses `Type = Semaphore`, `ApiKey` and the optional `SenderName`.
Load the key from a secret store or `SmsBridge__Providers__semaphore__ApiKey`.
`SenderName` must be a sender name that is registered and active on the account;
omit it to let Semaphore apply the account's default sender name, and note that
the send is rejected when the account has no registered sender name at all.
`SmsMessage.From` overrides the configured sender name.

The adapter posts `apikey`, `number`, `message` and, when a sender is known,
`sendername` as `application/x-www-form-urlencoded` to
`https://api.semaphore.co/api/v4/messages`. The key travels in the request body
rather than the query string so it cannot reach request-line logs, and automatic
redirects are disabled so a redirect cannot repost it elsewhere.

Semaphore reads a comma in `number` as a recipient list, so SMSBridge rejects a
recipient containing a comma before sending rather than fanning one message out
to several phones. Bulk sending, the priority and OTP endpoints, message lookup
and the account endpoints are out of scope.

A 2xx response whose first record carries a usable `message_id` is acceptance
with that message ID, not delivery; `queued` and `sent` are mapped to those
statuses and `pending` to accepted. A first record with status `failed` or
`refunded` is a non-transient rejection and its message ID is discarded.
Semaphore splits a body over 160 characters into several segments, so a longer
message can return more than one record; SMSBridge reports the first. Other 2xx
bodies, HTTP 408, server errors, timeouts and transport failures may have been
accepted and suppress failover; HTTP 429 is transient; other 4xx responses are
non-transient. Error messages never include the provider's response text.
Logged header values are redacted on the registered client.

Semaphore applies a documented limit of 120 calls per minute to this endpoint
and silently ignores a message whose body starts with the word `TEST`.

Reviewed December 5, 2026: the [Semaphore API documentation](https://semaphore.co/docs)
and [FAQ](https://semaphore.co/faq). The documentation gives no success example,
HTTP status code or error schema for `POST /api/v4/messages`, so the adapter
keys acceptance off any 2xx with a usable `message_id` and maps failures by HTTP
status without parsing error bodies. No live SMS or credentials were used:
Philippine account provisioning, sender-name approval, the exact error payloads
and the response shape for a segmented message remain unverified.

## Gupshup

{% include provider-availability.html id="gupshup" %}

```csharp
.UseGupshup("gupshup", o =>
{
    o.UserId = "your-gupshup-user-id";
    o.Password = "your-gupshup-password";
    o.From = "YOURID";
})
```

Configuration uses `Type = Gupshup`, `UserId`, `Password` and `From`. Load the
password from a secret store or `SmsBridge__Providers__gupshup__Password`.
`From` is the approved sender ID (mask) for the account; `SmsMessage.From`
overrides it.

The adapter posts `method=sendMessage`, `send_to`, `msg`, `msg_type`, `mask`,
`userid`, `password`, `auth_scheme=PLAIN`, `v=1.1` and `format=JSON` as
`application/x-www-form-urlencoded` to
`https://enterprise.smsgupshup.com/GatewayAPI/rest`. The credentials travel in
the request body rather than headers or the query string so they cannot reach
request-line logs, and automatic redirects are disabled so a redirect cannot
repost them elsewhere. Use E.164 for the recipient. The adapter sends Indian
numbers as `91…` without the leading `+` and leaves ten-digit Indian numbers
as supplied. For other destinations, it uses `00` followed by the country code
and number. Numbers already starting with `00` keep that prefix. International
sending requires an account enabled for that route. See the [international
number guide](https://docs.gupshup.io/docs/send-messages-to-international-numbers).

A body containing characters outside Latin-1, such as Devanagari or emoji,
uses `msg_type=Unicode_Text`. Other bodies use `TEXT`. Gupshup accepts commas
and pipes in `send_to` for bulk sends. SMSBridge rejects both separators
because each send targets one recipient.
[Single-number send](https://docs.gupshup.io/docs/send-message-to-single-number) ·
[Recipient lists](https://docs.gupshup.io/docs/send-message-to-multiple-numbers)

A 2xx response of the form `{"response":{"status":"success","id":"..."}}`
(status compared case-insensitively) is acceptance with that message ID, not
delivery. `status` `error` is a non-transient rejection whose error code is the
numeric `id` Gupshup returns. Other 2xx bodies, HTTP 408, server errors,
timeouts and transport failures may have been accepted and suppress failover;
HTTP 429 is transient; other 4xx responses are non-transient. Error messages
never include the provider's response text.

The adapter uses mocked responses in tests for acceptance, provider errors
and interrupted responses.

## SMSPortal

{% include provider-availability.html id="smsportal" %}

```csharp
.UseSmsPortal("smsportal", o =>
{
    o.ClientId = "your-client-id";
    o.ApiSecret = "your-api-secret";
    o.From = "MyApp";
})
```

Configuration uses `Type = SmsPortal`, `ClientId`, `ApiSecret` and `From`.
Enable the REST API channel for your account and create its credentials in the
SMSPortal control panel. Load the secret from a secret store or
`SmsBridge__Providers__smsportal__ApiSecret`; never commit credentials.

The adapter obtains a token for each send with a Basic-authenticated
`POST https://rest.smsportal.com/Authentication`, then uses the returned
`schema` and `token` in the Authorization header of `POST /v3/BulkMessages`.
Tokens are not cached and submissions are never automatically replayed.
Redirects are disabled and logged headers are redacted for both requests.

Each request contains one message. Supply an international recipient, such as
`+27820000000`; the leading `+` is removed on the wire. Recipient lists are
rejected. `From` supplies `sendOptions.senderId`, with `SmsMessage.From` taking
precedence. Sender IDs have a maximum of 11 characters and actual availability
depends on the destination network. Optional `SmsMessage.Metadata["customerId"]`
is forwarded as the message's `customerId` (maximum 100 characters). Message
content is sent as JSON, including Unicode. This adapter implements immediate
outbound SMS; scheduling, bulk sends and delivery webhooks are outside its scope.

Acceptance requires `statusCode = 0`, no send-wide errors or message faults,
exactly one enqueued message and a positive `sendResponse.eventId`. That event
ID is returned as `ProviderMessageId`; acceptance does not confirm delivery.
Errors and faults produce failures, with generic error text to keep provider
responses (which can contain message content) out of application logs.

Authentication failures occur before submission, so transient authentication
failures can safely fail over. Submission HTTP 408, 5xx, transport failures,
timeouts and malformed acknowledgements may have been accepted and suppress
failover. HTTP 408 and 429 are transient; other 4xx responses are permanent. A documented
`InternalServerError` in a send-wide error is transient and ambiguous.

Official references: [REST overview](https://docs.smsportal.com/docs/rest) ·
[Token authentication](https://docs.smsportal.com/reference/post_authentication) ·
[REST v3 sending](https://docs.smsportal.com/reference/bulkmessages_postv3) ·
[Error codes](https://docs.smsportal.com/docs/rest-error-codes).
See the [contract verification notes](smsportal-contract-verification.html) for
implementation decisions and test coverage. Tests use mocked responses; no live
SMSPortal send has been performed.

## Sendly

{% include provider-availability.html id="sendly" %}

```csharp
.UseSendly("sendly", o =>
{
    o.ApiKey = "publicKey.secret";
    o.SenderId = "MyApp";
    o.Route = "TRANSACTIONAL"; // default
})
```

Configuration uses `Type = Sendly`, `ApiKey`, `SenderId` and optional `Route`
(default `TRANSACTIONAL`). Generate the key on the API keys page of the Sendly
dashboard; it is the full `publicKey.secret` value. Load it from a secret store or
`SmsBridge__Providers__sendly__ApiKey`; never commit credentials.

The adapter sends `POST https://sendly.ng/api/v1/messages/send` with
`Authorization: Bearer <key>` and a JSON body with `channel = "sms"`,
`senderId`, `route`, `recipient` and `content`. `SmsMessage.From` overrides the
configured sender ID, which must be approved in Sendly. Each request carries an
`Idempotency-Key`: a new random value per send, or
`SmsMessage.Metadata["idempotencyKey"]` when supplied (1-255 visible ASCII
characters). Reuse the same key to retry an ambiguous send without a second
message. One recipient is sent per request; lists are rejected before sending.
Redirects are disabled and logged headers are redacted.

A response with `data.messageId` is accepted and that ID is returned as
`ProviderMessageId`; acceptance does not confirm delivery. Structured
`error` responses (unapproved sender, opted-out contact, balance or validation)
are permanent failures using the provider's `error.code`, such as `SEND_FAILED`.
Provider error text is never returned, because it can quote recipients or content.
HTTP 408, 5xx, transport failures, timeouts and malformed acknowledgements may
have been accepted and suppress failover. HTTP 429 is transient and safe to
fail over; other 4xx responses are permanent.

Official reference: [Sendly developer API](https://www.sendly.ng/developers).
Tests use mocked responses; no live Sendly send has been performed.

## Telerivet

{% include provider-availability.html id="telerivet" %}

```csharp
.UseTelerivet("telerivet", o =>
{
    o.ApiKey = "your-api-key";
    o.ProjectId = "PJ2ad0100821a98bea";
    o.RouteId = "RT2a586298d3412adf"; // optional
})
```

Configuration uses `Type = Telerivet`, `ApiKey`, `ProjectId` and optional
`RouteId`. Create an API client with the *Send messages* permission on the
Developer API settings page; the project and route IDs are listed on the API keys
page. Without `RouteId`, Telerivet uses the project's default sender route. Load
the key from a secret store or `SmsBridge__Providers__telerivet__ApiKey`.

The adapter sends `POST https://api.telerivet.com/v1/projects/{ProjectId}/messages/send`
with the API key as the HTTP Basic username (never the `api_key` query parameter)
and a JSON body with `message_type = "sms"`, `to_number`, `content` and
`route_id` when configured. The route determines the sender, so
`SmsMessage.From` is not used. One recipient is sent per request. Redirects are
disabled and logged headers are redacted.

The returned message `id` becomes `ProviderMessageId`. `queued` and
`failed_queued` (Telerivet will retry) map to `Queued`, `sent` to `Sent` and
`delivered` to `Delivered`. When Message Review holds the send
(`status = pending_review`), the result is accepted with the
`scheduled_message_id`. `failed`, `cancelled` and `not_delivered` are permanent
failures. JSON `error` responses use the provider's `error.code`, such as
`invalid_param`; error text and parameter names are never returned. HTTP 408,
5xx (including 502 without a JSON body), transport failures, timeouts and
malformed acknowledgements may have been accepted and suppress failover. HTTP
429 is transient; other 4xx responses, including 402 for an unpaid account, are
permanent.

Official reference: [Telerivet REST API](https://telerivet.com/api/rest)
([send a message](https://telerivet.com/api/rest/curl#Project.sendMessage)).
Tests use mocked responses; no live Telerivet send has been performed.


## Hubtel

**Unreleased:** available in source; not included in the published NuGet release.

```csharp
.UseHubtel("hubtel", o =>
{
    o.ClientId = configuration["Hubtel:ClientId"];
    o.ClientSecret = configuration["Hubtel:ClientSecret"];
    o.From = "MyApp";
    // Set the HTTPS origin assigned to your SMS account if different:
    // o.BaseUrl = "https://sms.hubtel.com";
})
```

Configuration registration uses `Type = Hubtel`, `ClientId`, `ClientSecret`,
`From` and optional `BaseUrl`, either alongside `Type` or under `Settings`.
Keep credentials in user secrets, environment variables or a managed secret store.
For example, use `SmsBridge__Providers__hubtel__ClientSecret`.

The adapter implements issue #47's Quick Send GET API at
`{BaseUrl}/v1/messages/send`, with URL-encoded `clientid`, `clientsecret`, `from`,
`to` and `content` query parameters. `BaseUrl` defaults to the issue's
`https://devp-sms03726-api.hubtel.com`; that hostname has not been verified with
live credentials. Confirm the correct host for your account before sending.
Current business documentation lists `https://sms.hubtel.com`.
The base URL must be an HTTPS origin without user info, path, query or fragment.

Use an approved sender of at most 11 characters. `SmsMessage.From` overrides the
configured sender. Recipients use international digits without the leading `+`.
No national-number conversion is performed. One recipient is submitted per call.

A numeric SMS `status` of `0` plus a valid `messageId` on HTTP 2xx maps to
`Accepted`, not handset delivery. Documented nonzero rejection codes are permanent
failures even on HTTP 201. Missing, malformed, unknown or contradictory responses
retain uncertain acceptance. HTTP 408, 429, 5xx, timeouts and ambiguous connection
failures are transient and may have been accepted, suppressing automatic failover.
DNS resolution failures are transient and permit failover.

Hubtel recommends POST to avoid URL credentials, but this adapter follows the
issue's explicit GET scope. Factory HTTP logging and automatic redirects are
disabled. Application proxies and custom HTTP instrumentation must also avoid
recording these URLs: they contain credentials, destination and message content.
No Hubtel webhook parser is included.

See the [Quick Send reference](https://developers.hubtel.com/docs/api/v1/sms/send-sms-quick),
[response codes](https://developers.hubtel.com/docs/api/v1/sms) and
[contract verification notes](hubtel-contract-verification.html).
Tests use mocked responses; no live Hubtel send has been performed.


## GatewayAPI

**Unreleased:** available in source; not included in the published NuGet release.

This adapter uses the current **Mobile Messaging API**, revising issue #46's
legacy REST scope. GatewayAPI chooses SMS or RCS according to account settings,
recipient capabilities and network. A send does not guarantee SMS transport.

```csharp
.UseGatewayApi("gatewayapi", o =>
{
    o.ApiToken = configuration["GatewayApi:ApiToken"];
    o.From = "MyApp";
    // EU accounts must use their matching endpoint and credentials:
    // o.BaseUrl = "https://messaging.gatewayapi.eu";
})
```

For configuration-based registration:

```json
{
  "SmsBridge": {
    "DefaultProvider": "gatewayapi",
    "Providers": {
      "gatewayapi": {
        "Type": "GatewayApi",
        "From": "MyApp",
        "BaseUrl": "https://messaging.gatewayapi.com"
      }
    }
  }
}
```

Supply `ApiToken` through user secrets, a managed secret store, or
`SmsBridge__Providers__gatewayapi__ApiToken`. Do not include the `Token` prefix.
The same fields also bind beneath the provider's `Settings` section.
`BaseUrl` defaults to `https://messaging.gatewayapi.com`; only that origin and
`https://messaging.gatewayapi.eu` are supported.

The adapter sends one JSON object to `POST /mobile/single` with `sender`,
`message` and a numeric `recipient`, authenticated through
`Authorization: Token {ApiToken}`. Recipients must be international digits with
an optional leading `+`, no leading zero, at most 15 digits and numeric value
greater than 1000. Lists and national-number conversion are not supported.
`SmsMessage.From` overrides the configured sender. The API accepts sender lengths
of 3–18 characters; downstream SMS routes normally limit this to 11 alphanumeric
or 15 numeric characters. Use a sender approved for the destination.

UTF-8 message text is limited to 39,015 Unicode characters. GatewayAPI detects
the transmission encoding automatically. No legacy `encoding`, `recipients`
array, `callback_url`, message class or numeric `ids` response is used.

For optional application-controlled webhook correlation, set
`SmsMessage.Metadata["GatewayApi.Reference"]`. A nonblank value is sent as
`reference`. It is a correlation value, not an idempotency key; repeating it can
submit another message. Use an opaque value without phone numbers or message text.

HTTP `202` with a nonblank string `msg_id` and matching numeric `recipient`
returns `SmsDeliveryStatus.Accepted`. IDs are opaque strings: callers must not
assume integers or a permanently fixed ULID format. HTTP 400/403/422 are request
rejections unless the response contains conflicting acceptance evidence. Provider
validation details may echo submitted input, so raw error bodies are not returned
or logged. HTTP 408/429/5xx, timeouts, ambiguous transport errors and unexpected
acknowledgements suppress automatic failover because acceptance is uncertain.
DNS resolution errors are transient and allow failover. Headers are redacted in
factory logs and automatic redirects are disabled.

Delivery reporting requires webhooks configured in the GatewayAPI dashboard.
There is no per-message callback URL or status-polling endpoint. Insufficient
credit can produce a later `REJECTED` event after a successful `202` submission.
Applications must verify webhook HMAC signatures against the raw body before
processing events. This outbound adapter does not register a GatewayAPI webhook
parser or verifier; delivery-event handling remains in the application.

See the [Messaging API overview](https://gatewayapi.com/docs/message/overview/),
[current OpenAPI schema](https://messaging.gatewayapi.com/openapi.json) and
[contract verification notes](gatewayapi-contract-verification.html).
No live sends were performed.

## 46elks {#fortysixelks}

{% include provider-availability.html id="fortysixelks" %}

```csharp
.UseFortySixElks("elks", o =>
{
    o.ApiUsername = configuration["FortySixElks:ApiUsername"];
    o.ApiPassword = configuration["FortySixElks:ApiPassword"];
    o.From = "MyApp";
    // Optional delivery-report webhook, sent as whendelivered:
    // o.CallbackUrl = "https://example.com/webhooks/46elks";
})
```

For configuration-based registration:

```json
{
  "SmsBridge": {
    "DefaultProvider": "elks",
    "Providers": {
      "elks": {
        "Type": "FortySixElks",
        "From": "MyApp",
        "CallbackUrl": "https://example.com/webhooks/46elks"
      }
    }
  }
}
```

Supply `ApiUsername` and `ApiPassword` from the 46elks dashboard through user
secrets, a managed secret store or `SmsBridge__Providers__elks__ApiPassword`.
The same fields also bind beneath the provider's `Settings` section.

The adapter sends one form-encoded `POST https://api.46elks.com/a1/sms` with
`from`, `to` and `message`, authenticated with HTTP Basic auth
(`ApiUsername:ApiPassword`). `SmsMessage.To` must be E.164, for example
`+46700000000`; lists and national numbers are rejected before sending.
`SmsMessage.From` overrides the configured sender. A sender is either a text
sender ID of at most 11 ASCII letters and digits starting with a letter, or an
E.164 number (needed if recipients should be able to reply). Message encoding and
splitting into parts are handled by 46elks.

When `CallbackUrl` is set, it is sent as `whendelivered` and 46elks POSTs a
form-encoded delivery report (`id`, `status` of `sent`, `delivered` or `failed`,
and `delivered` time) whenever the status changes. It must be an absolute HTTP(S)
URL; 46elks allows Basic auth credentials in it, so prefer HTTPS. Parsing those
callbacks remains an application responsibility. The `dryrun`, `flashsms` and
`dontlog` options are not exposed.

A 2xx JSON response with an opaque `id` and `status` `created` returns
`SmsDeliveryStatus.Accepted`; `sent` and `delivered` map to their matching
statuses. `status` `failed` is a permanent failure that keeps the message ID.
46elks does not document its error bodies, which are often plain text, so they
are never copied into results or logs. HTTP 4xx other than 408/429 are
permanent rejections; a 3xx is reported as possibly accepted. HTTP 408/429/5xx, timeouts, ambiguous transport errors and
unexpected acknowledgements are reported as possibly accepted and suppress
automatic failover, because 46elks offers no idempotency key. DNS resolution
errors are transient and allow failover. Headers are redacted in factory logs and
automatic redirects are disabled.

See [Send SMS](https://46elks.com/docs/send-sms),
[SMS delivery reports](https://46elks.com/docs/sms-delivery-reports) and the
[contract verification notes](fortysixelks-contract-verification.html).
No live sends were performed.

## BulkSMSNigeria

{% include provider-availability.html id="bulksmsnigeria" %}

```csharp
.UseBulkSmsNigeria("bsng", o =>
{
    o.ApiToken = configuration["BulkSmsNigeria:ApiToken"];
    o.From = "SMSBridge";
    // Optional:
    // o.Gateway = "otp";                       // direct-refund (default), international, corporate, direct-corporate, otp
    // o.CallbackUrl = "https://example.com/sms/callback?secret=...";
    // o.UseSandbox = true;                     // simulated sends, no delivery or charge
})
```

Configuration uses `Type = BulkSmsNigeria` with `ApiToken`, `From`, and optional
`Gateway`, `CallbackUrl` and `UseSandbox`. Supply `ApiToken` from a secret store or
`SmsBridge__Providers__bsng__ApiToken`; do not include the `Bearer` prefix. The
sandbox uses the same token.

The adapter sends one JSON `POST https://www.bulksmsnigeria.com/api/v2/sms` (or
`/api/sandbox/v2/sms` when `UseSandbox` is true) with `Authorization: Bearer {ApiToken}`
and the fields `from`, `to` and `body`, plus `gateway` and `callback_url` when set.
`SmsMessage.To` must be an international number such as `+2348012345678`; the `+` is
removed on the wire and national numbers (`080…`) and lists are rejected before sending.
`SmsMessage.From` overrides the configured sender ID (at most 11 characters, approved on
your account). When `unicode` is false, its default, BulkSMSNigeria converts curly quotes,
dashes and accented letters to plain equivalents and strips emoji, so the adapter sends
`unicode: true` whenever the body contains any non-ASCII character (billed at Unicode rates).

`Gateway` must be one of the documented routes. The corporate and OTP routes only reach
networks where the sender ID is approved; BulkSMSNigeria may fall back to `direct-refund`.
`CallbackUrl` must be HTTPS. Its webhooks are unsigned, so include a long random secret
in the URL and verify it in your handler; parsing callbacks remains an application concern.

`status: "success"` with a `data.message_id` (or `data.id` in the code examples) and, when
present, `code: "BSNG-0000"` returns `SmsDeliveryStatus.Accepted`. A documented
`status: "error"` envelope returns its `BSNG-xxxx` code as `ErrorCode`; BulkSMSNigeria
states these neither send nor charge, so they are permanent, except rate limiting
(`BSNG-4003` / HTTP 429), which is transient and allows failover. A duplicate rejection
(`BSNG-2012`, identical text to the same recipient within a minute) means an earlier copy
was sent, so it is reported as possibly accepted and suppresses failover. Server errors (HTTP 5xx, `BSNG-4000/4001/5000/5001`), HTTP 3xx,
HTTP 408, timeouts, ambiguous transport errors and unexpected acknowledgements are reported
as possibly accepted and suppress failover. Provider messages are never copied into results.
Cost, currency and route metadata are not surfaced because `SmsSendResult` has no metadata.

See the [API reference](https://www.bulksmsnigeria.com/api) and the
[contract verification notes](bulksmsnigeria-contract-verification.html). No live sends were performed.

## MultiTexter

{% include provider-availability.html id="multitexter" %}

```csharp
.UseMultiTexter("multitexter", o =>
{
    o.Email = configuration["MultiTexter:Email"];
    o.Password = configuration["MultiTexter:Password"];
    o.SenderName = "SMSBridge";
    o.ForceDndDelivery = false; // true sends forcednd=1 to reach DND numbers
})
```

Configuration uses `Type = MultiTexter` with `Email`, `Password`, `SenderName` and
optional `ForceDndDelivery`. Keep the password in a secret store or
`SmsBridge__Providers__multitexter__Password`.

The adapter sends one JSON `POST https://app.multitexter.com/v2/app/sms` with `email`,
`password`, `message`, `sender_name`, `recipients` and `forcednd` (`"1"` or `"0"`). The
endpoint path is fixed: MultiTexter's `/v2/app/sendsms` is a separate Bearer-token variant,
not an alias for the email/password request. Because credentials travel in the request
body, automatic redirects are disabled and request bodies are never logged.
`SmsMessage.To` must be an international number such as `+2348012345678`; the `+` is
removed and lists are rejected. `SmsMessage.From` overrides `SenderName` (at most 11 characters).

MultiTexter answers HTTP 200 for both outcomes. `status: 1` with a `msgid` returns
`SmsDeliveryStatus.Accepted`. A negative `status` (documented: `-2` invalid email or
password, `-6` invalid or empty recipient) is a permanent failure whose `ErrorCode` is the
status value. HTTP 3xx/408/429/5xx, timeouts, ambiguous transport errors and unexpected bodies
are reported as possibly accepted and suppress failover. Provider messages are never copied
into results. Delivery reports and scheduling are outside this adapter's scope.

See the [developer page](https://www.multitexter.com/developers),
[Postman collection](https://documenter.getpostman.com/view/2209864/TzzGFY4f) and the
[contract verification notes](multitexter-contract-verification.html). No live sends were performed.

## The SMS Works {#thesmsworks}

{% include provider-availability.html id="thesmsworks" %}

```csharp
.UseTheSmsWorks("smsworks", o =>
{
    o.JwtToken = configuration["TheSmsWorks:JwtToken"]; // exactly as generated, e.g. "JWT eyJ..."
    o.Sender = "SMSBridge";
    // o.DeliveryReportUrl = "https://example.com/webhooks/smsworks";
})
```

Configuration uses `Type = TheSmsWorks` with `JwtToken`, `Sender` and optional
`DeliveryReportUrl`. Generate the token in the API Key section of your SMS Works account
and store it in a secret store or `SmsBridge__Providers__smsworks__JwtToken`.

The adapter sends one JSON `POST https://api.thesmsworks.co.uk/v1/message/send` with
`sender`, `destination` and `content`, plus `deliveryreporturl` when set. The documented
`Authorization` value is the token itself, so the adapter sends `JwtToken` verbatim
without adding a `Bearer` scheme. `SmsMessage.To` must be international, such as
`+447700900000`; the `+` is removed because the API rejects `+` and `00` prefixes, and
national `07…` numbers are rejected before sending. `SmsMessage.From` overrides `Sender`,
which must be 3–11 letters and digits (no spaces) or a numeric sender of up to 15 digits.
Content is limited to 1,280 characters by the API (error 4002).

Sends are documented to answer HTTP 201 with a message ID, but no response body is
documented. The adapter accepts any 2xx with a `messageid` (or `messageId`): `SENT`
returns `Sent`, `DELIVERED` returns `Delivered`, and any other or missing status returns `Accepted`.
`REJECTED`, `EXPIRED` and `UNDELIVERABLE` are permanent failures that keep the ID.
HTTP 4xx (other than 408/429) without a message ID are permanent rejections, and a 3xx is reported as possibly accepted; documented codes such as `4004` (invalid
destination), `4011` (not authenticated), `4021` (insufficient credit) or `4034`
(international not enabled) become `ErrorCode` when present in the body, otherwise the
HTTP status is used. HTTP 408/429/5xx, timeouts, ambiguous transport errors and unexpected
acknowledgements are reported as possibly accepted and suppress failover. Provider
messages are never copied into results. Batch, scheduling and OTP endpoints are out of scope.

See the [developer zone](https://thesmsworks.co.uk/developers),
[API reference](https://api.thesmsworks.co.uk/docs/api-reference.html) and the
[contract verification notes](thesmsworks-contract-verification.html). No live sends were performed.

## FireText

{% include provider-availability.html id="firetext" %}

```csharp
.UseFireText("firetext", o =>
{
    o.ApiKey = configuration["FireText:ApiKey"];
    o.From = "SMSBridge";
})
```

Configuration uses `Type = FireText` with `ApiKey` and `From`. Generate the key under
Settings > API in your FireText account and keep it in a secret store or
`SmsBridge__Providers__firetext__ApiKey`.

The adapter sends one form-encoded `POST https://www.firetext.co.uk/api/sendsms` with
`apiKey`, `to`, `from`, `message` and `unicode=2` (FireText's documented auto-detect, so
non-GSM text is sent as Unicode only when needed). POST keeps the key and message out of
the URL, and redirects are disabled. `SmsMessage.To` must be international, such as
`+447700900123`; the `+` is removed as the docs require and national `07…` numbers and
lists are rejected before sending. `From` (or `SmsMessage.From`) must be 3–11 letters or
digits. Messages are limited to the documented 612 characters.

FireText replies in plain text as `<status>:<credits> <description>`, for example
`0:1 SMS successfully queued`, and returns the message identifier in the `X-Message`
response header. Status `0` returns `SmsDeliveryStatus.Accepted` with that identifier.
Documented statuses `1`–`12` (for example `1` authentication, `2` destination, `3` sender,
`7` insufficient credit) are permanent failures whose `ErrorCode` is the status number.
FireText does not document HTTP error statuses, rate limits or duplicate protection, so
HTTP 408/429/5xx, timeouts, ambiguous transport errors and unrecognised replies are reported
as possibly accepted and suppress failover. Provider text is never copied into results.

See the [API documentation](https://www.firetext.co.uk/docs#sendingsms) and the
[contract verification notes](firetext-contract-verification.html). No live sends were performed.

## SignalWire

{% include provider-availability.html id="signalwire" %}

```csharp
.UseSignalWire("signalwire", o =>
{
    o.SpaceName = "acme";                 // https://acme.signalwire.com
    o.ProjectId = configuration["SignalWire:ProjectId"];
    o.ApiToken = configuration["SignalWire:ApiToken"];
    o.From = "+15551234567";              // a purchased SignalWire number
    // o.StatusCallbackUrl = "https://example.com/webhooks/signalwire";
})
```

Configuration uses `Type = SignalWire` with `SpaceName`, `ProjectId`, `ApiToken`, `From`
and optional `StatusCallbackUrl`. `SpaceName` is only the subdomain before
`.signalwire.com`. The API token needs the Messaging scope.

The adapter uses the Compatibility (LaML) API: one form-encoded
`POST https://{space}.signalwire.com/api/laml/2010-04-01/Accounts/{ProjectId}/Messages`
with `To`, `From` and `Body` (plus `StatusCallback` when set), authenticated with HTTP Basic
`ProjectId:ApiToken`. `To` and `From` must be E.164. Headers are redacted in factory logs
and redirects are disabled.

A created message (documented as HTTP 201) with a `sid` returns success: `queued` maps to
`Queued`, `initiated` to `Accepted`, `sending`/`sent` to `Sent` and `delivered` to
`Delivered`; any other or missing status on a created message returns `Accepted`.
`failed` and `undelivered` are permanent failures that keep the `sid` and use
`error_code` when present. 400/422 bodies contribute their numeric `code` (for example
`21211` invalid To, `21210` From not a purchased number, `21606` To not a mobile number) as
`ErrorCode`; other 4xx, including the plain-text `Unauthorized` 401, are permanent;
a 3xx is reported as possibly accepted.
Code `20429` (throughput exceeded) is transient. HTTP 408/429/5xx, timeouts, ambiguous
transport errors and unexpected acknowledgements are reported as possibly accepted and
suppress failover, because no idempotency is documented. Free-trial projects can only send
to verified numbers.

See [Create a Message](https://signalwire.com/docs/compatibility-api/rest/messages/create-message),
[error codes](https://signalwire.com/docs/compatibility-api/rest/error-codes) and the
[contract verification notes](signalwire-contract-verification.html). No live sends were performed.

## Telesign

{% include provider-availability.html id="telesign" %}

```csharp
.UseTelesign("telesign", o =>
{
    o.CustomerId = configuration["Telesign:CustomerId"];
    o.ApiKey = configuration["Telesign:ApiKey"];
    o.MessageType = "ARN"; // ARN (default), OTP or MKT
})
```

Configuration uses `Type = Telesign` with `CustomerId`, `ApiKey` and optional `MessageType`.

The adapter sends one form-encoded `POST https://rest-ww.telesign.com/v1/messaging` with
`phone_number`, `message` and `message_type`, using Telesign's documented Basic
authentication (base64 of `CustomerID:APIKey`). Telesign also documents HMAC Digest
signing; it is not used because the published string-to-sign template and worked example
disagree. `SmsMessage.To` must be international; the `+` is removed. Messages are limited
to the documented 1,600 characters. `SmsMessage.From` is ignored: custom sender IDs must be
enabled by Telesign Support.

Telesign asks clients to code against `status.code`. `290` (message in progress) returns
`Accepted` with the `reference_id`; `292`, `203` and `200` map to `Queued`, `Sent` and
`Delivered`. Final transaction failures (for example `211`, `220`, `237`, `502`–`521`) are
failures that keep the reference, with `210`, `503` and `505` marked transient. Documented
400/401/429 codes (`11xxx` invalid parameter, `12xxx` missing parameter, `10xxx`
authentication or limits) become `ErrorCode` and are permanent, except `10019` (rate limit),
which is transient and allows failover. `10000` (system unavailable), HTTP 408/429/5xx,
timeouts, ambiguous transport errors and unexpected replies are reported as possibly
accepted and suppress failover. Error bodies echo a `reference_id`, so it is not treated as
acceptance. Headers are redacted and redirects are disabled.

See [Send an SMS](https://developer.telesign.com/enterprise/reference/sendsms),
[authentication](https://developer.telesign.com/enterprise/docs/authentication) and the
[contract verification notes](telesign-contract-verification.html). No live sends were performed.

## Sendchamp

{% include provider-availability.html id="sendchamp" %}

```csharp
.UseSendchamp("sendchamp", o =>
{
    o.ApiKey = configuration["Sendchamp:ApiKey"];
    o.Sender = "Sendchamp";   // an approved sender ID, or "Sendchamp"
    o.Route = "non_dnd";      // dnd, non_dnd (default) or international
})
```

Configuration uses `Type = Sendchamp` with `ApiKey`, `Sender` and optional `Route`. Copy
the Public/Access key from Account Settings > API Keys & Webhooks; do not include the
`Bearer` prefix.

The adapter sends one JSON `POST https://api.sendchamp.com/api/v1/sms/send` with
`Authorization: Bearer {ApiKey}` and `to` (an array holding the single recipient),
`message`, `sender_name` and the required `route`. `SmsMessage.To` must be international,
such as `+2348012345678`; the `+` is removed and lists are rejected. `SmsMessage.From`
overrides `Sender`. No sandbox host is documented.

`status: "success"` with a `data.id` returns success: the documented submission status
`processing` (and `PENDING`) maps to `Accepted`, `SENT` to `Sent` and `DELIVERED` to
`Delivered`. `FAILED`, `LOW FUNDS`, `REJECTED` and `EXPIRED` are permanent failures that keep
the ID. HTTP 400, 401, 403 (including insufficient funds, whose documented body is not
valid JSON), 404 and 405 are permanent; a 3xx is reported as possibly accepted; HTTP 429 is documented as a rate-limit refusal, so it
is transient and allows failover. HTTP 408/5xx, timeouts, ambiguous transport errors and
unexpected acknowledgements are reported as possibly accepted and suppress failover.
Headers are redacted and redirects are disabled.

See [Send SMS](https://sendchamp.readme.io/reference/send-sms-api),
[error codes](https://sendchamp.readme.io/reference/error-codes-1) and the
[contract verification notes](sendchamp-contract-verification.html). No live sends were performed.

## SMSBoosting

{% include provider-availability.html id="smsboosting" %}

```csharp
services.AddSmsBridge(opts =>
    {
        opts.DefaultProvider = "smsboosting";
        opts.Providers["smsboosting"] = new SmsProviderOptions { Type = SmsProviderType.SmsBoosting };
    })
    .UseSmsBoosting("smsboosting", o =>
    {
        o.ApiKey = configuration["SmsBoosting:ApiKey"];
        o.From = "MyApp";
        // o.SmsType = "otp";
        // o.BaseUrl = "https://login.smsboosting.com/sms-boot/sms/boosting/v1";
    });
```

Configuration uses `Type = SmsBoosting` with `ApiKey`, `From` and optional `SmsType`
and `BaseUrl`. The key is a workspace interface key (type API); do not include the
`Bearer` prefix.

The adapter sends one JSON `POST {BaseUrl}/messages/simple` with
`Authorization: Bearer {ApiKey}` and `numbers` (the single E.164 recipient without the
leading `+`), `content`, plus optional `from` and `smstype`. `SmsMessage.From` overrides
`From`. Destination-market sender rules and routing are applied upstream, so SMSBoosting
is useful as an additional route for selected destinations without replacing an existing
provider.

Responses use a Jeecg-style envelope `{ success, code, message, result }`. A send is
accepted only when `success` is true, the HTTP status is 2xx and `result` carries a query
id (`id`, `messageId`, `msgId` or `queryId`); that id can be used with the documented
`POST /status` lookup. `success: false` is a permanent rejection reported with the
envelope `code`. HTTP 408/429/5xx are transient, and 408/5xx are reported as possibly
accepted to suppress duplicate delivery on failover. Unexpected acknowledgements and
transport errors are also reported as possibly accepted. Headers are redacted and
redirects are disabled so the Bearer key cannot be replayed to another host.

See `https://smsboosting.com`. No live sends were performed for this adapter.

## Clickatell

{% include provider-availability.html id="clickatell" %}

```csharp
.UseClickatell("clickatell", o =>
{
    o.ApiKey = configuration["Clickatell:ApiKey"];
    // o.From = "+15550001111";   // optional two-way number; required for two-way in the USA
})
```

Configuration uses `Type = Clickatell` with `ApiKey` and optional `From`. Use the
integration API key from the Clickatell portal as-is; the One API sends it as the raw
`Authorization` header value, without a `Bearer` prefix.

The adapter sends one JSON `POST https://platform.clickatell.com/v1/message` with
`messages` holding a single `{ channel: "sms", to, content }` item, plus `from` when set.
`SmsMessage.To` must be international, such as `+27821234567`; the `+` is removed and lists
are rejected. `SmsMessage.From` overrides `From`; a `+`-prefixed number is sent without the
`+`, like the recipient, and a blank `From` setting means no sender.

HTTP 202 with `accepted: true` and an `apiMessageId` returns success with status
`Accepted`; the `apiMessageId` is the ID used for status queries. Clickatell error codes are
kept in `ErrorCode` (for example `25` invalid recipient, `20` insufficient balance, `1`
invalid API key); their descriptions are not copied. A message returned with
`accepted: false` is a permanent failure. Error `43` (rate limit) is transient
and allows failover. Errors `18`/`19`, HTTP 408/429/5xx, timeouts, ambiguous transport
errors, a 3xx and unexpected acknowledgements are reported as possibly accepted and suppress
failover. Other 4xx responses are permanent. Headers are redacted and redirects are disabled.

See the [One API reference](https://help.clickatell.com/developers-api-reference/reference/one-api),
[status codes and errors](https://help.clickatell.com/developers-documentation/channels/whatsapp-and-sms-one-api/status-codes-and-errors)
and the [contract verification notes](clickatell-contract-verification.html). No live sends were performed.

## SMSLive247

{% include provider-availability.html id="smslive247" %}

```csharp
.UseSmsLive247("smslive247", o =>
{
    o.ApiKey = configuration["SmsLive247:ApiKey"];
    o.SenderId = "MyBrand";
})
```

Configuration uses `Type = SmsLive247` with `ApiKey` and `SenderId`. Copy the Developer API
Key from My Account > Account Details; do not include the `Bearer` prefix.

The adapter sends one JSON `POST https://api.smslive247.com/api/v5/sms` with
`Authorization: Bearer {ApiKey}` and `senderID`, `messageText` and `phoneNumber`.
`SmsMessage.To` must be international, such as `+2348012345678`; the phone number format is
not documented, so the international digits are sent without the `+`. `SmsMessage.From`
overrides `SenderId`.

HTTP 2xx with a `messageID` (at the top level or under `data`) returns success with status
`Accepted`. HTTP 401 and other 4xx responses are permanent, as is a 2xx carrying the
documented error envelope (`code` 400 to 599 and no `messageID`). No rate-limit response is
documented, so HTTP 408/429/5xx, timeouts, ambiguous transport errors, a 3xx and
acknowledgements without a `messageID` are reported as possibly accepted and suppress
failover. Headers are redacted and redirects are disabled.

See the [API reference](https://smslive247api.readme.io/v5.0/reference/introduction) and the
[contract verification notes](smslive247-contract-verification.html). No live sends were performed.

## Eudor

{% include provider-availability.html id="eudor" %}

```csharp
.UseEudor("eudor", o =>
{
    o.BaseUrl = configuration["Eudor:BaseUrl"];   // the API host shared during integration
    o.ApiKey = configuration["Eudor:ApiKey"];
    o.SenderId = "BANKXYZ";
})
```

Configuration uses `Type = Eudor` with `BaseUrl`, `ApiKey` and `SenderId`. Eudor shares the
API host during onboarding, so `BaseUrl` is required and must be an absolute HTTPS URL
without credentials, query or fragment; surrounding whitespace, a trailing `/` and a trailing
`/v1` are removed, so a host shared as `https://host/v1` works.
Do not include the `Bearer` prefix in `ApiKey`.
When IP whitelisting is enabled, requests must come from a whitelisted server.

The adapter sends one JSON `POST {BaseUrl}/v1/sms/send` (the transactional single-recipient
operation, which reaches numbers on DND) with `Authorization: Bearer {ApiKey}` and `ref_id`,
`sender_id`, `recipient`, `message` and `unicode`. `ref_id` is a fresh random 15-character
reference for every request. `unicode` is set when the text is outside the GSM-7 alphabet.
`SmsMessage.To` must be international, such as `+2348012345678`. `SmsMessage.From` overrides
`SenderId`.

`status: "success"` with a `request_id` returns success with status `Accepted`; the
`request_id` is the ID used for delivery reports. `status` `failed` or `error`, HTTP 400 and
401 are permanent, with the documented `error` token (such as `invalid_recipient`) in
`ErrorCode`. HTTP 429 with Eudor's error body is the documented rate limit, so it is
transient and allows failover. HTTP 409 (reused `ref_id`), a 429 without that body, 408/5xx, timeouts, ambiguous transport errors, a 3xx and
unexpected acknowledgements are reported as possibly accepted and suppress failover.
Headers are redacted and redirects are disabled.

See the [Bulk SMS API v1.1](https://www.eudorng.com/docs/eudor-bulk-sms-api.pdf) and the
[contract verification notes](eudor-contract-verification.html). No live sends were performed.

## Sendozi

{% include provider-availability.html id="sendozi" %}

```csharp
.UseSendozi("sendozi", o =>
{
    o.ApiKey = configuration["Sendozi:ApiKey"];   // sk_test_… or sk_live_…
    o.Sender = "MyBrand";                          // approved sender ID, up to 11 characters
    o.Route = "transactional";                     // transactional or promotional (required)
})
```

Configuration uses `Type = Sendozi` with `ApiKey`, `Sender` and `Route`. The key needs the
`messages:send` scope; `sk_test_` keys use the sandbox and `sk_live_` keys send live
messages on the same host. Sendozi has no default route, so `Route` is required.

The adapter sends one JSON `POST https://api.sendozi.com/v1/sms/send` with
`Authorization: Bearer {ApiKey}`, a fresh `Idempotency-Key` per request, and `sender`,
`recipient`, `message` and `route`. Sendozi delivers to Nigerian mobile numbers only:
`SmsMessage.To` must be `+234` followed by a number on the 070, 071, 080, 081, 090 or 091
ranges (0700 and 0800 numbers are rejected). Other numbers fail locally without a request.
`SmsMessage.From` overrides `Sender`. Live promotional messages are only sent between 08:30
and 19:30 WAT; Sendozi queues sends outside that window.

HTTP 202 with `success: true` and a `data.message_id` returns success; `status: "queued"`
maps to `Queued`. Sendozi returns `message_id` only when the recipient was accepted, so a
batch with `accepted_count: 0` is a permanent `recipient_not_accepted` failure, and a batch
without a `message_id` otherwise is reported as possibly accepted with the `batch_id`. Sendozi error codes are
kept in `ErrorCode` (for example `invalid_recipient`, `insufficient_balance`,
`sender_id_not_approved`); their messages are not copied. 400, 401, 403, 404, 405 and 413
are permanent. 429 `rate_limit_exceeded` is a documented refusal, so it is transient and
allows failover. 409 `idempotency_conflict`, any other 429, 408/5xx, timeouts, ambiguous transport errors,
a 3xx and unexpected acknowledgements are reported as possibly accepted and suppress
failover. Headers are redacted and redirects are disabled.

See the [SMS API](https://sendozi.com/docs/sms-api), [errors](https://sendozi.com/docs/errors),
[rate limits](https://sendozi.com/docs/rate-limits) and the
[contract verification notes](sendozi-contract-verification.html). No live sends were performed.

## Orange SMS Africa and Middle East {#orange}

{% include provider-availability.html id="orange" %}

```csharp
.UseOrange("orange", o =>
{
    o.ClientId = configuration["Orange:ClientId"];
    o.ClientSecret = configuration["Orange:ClientSecret"];
    o.SenderAddress = "tel:+2250000";   // the country sender number, here Côte d'Ivoire
    o.SenderName = "MonService";        // optional approved sender name, up to 11 characters
})
```

Configuration uses `Type = Orange` with `ClientId`, `ClientSecret`, `SenderAddress` and an
optional `SenderName`. `SenderAddress` is the country sender number from the Orange table,
written as `tel:+2250000`, `+2250000` or `2250000`: for example `tel:+2210000` for Senegal,
`tel:+2370000` for Cameroon or `tel:+2430000` for DR Congo. Without `SenderName` Orange uses
its default sender; some countries now require an approved, whitelisted sender name.

The adapter gets an OAuth v3 token with `POST https://api.orange.com/oauth/v3/token`,
`grant_type=client_credentials` and HTTP Basic client authentication, and reuses it until ten
seconds before it expires (one hour). It then sends one JSON
`POST https://api.orange.com/smsmessaging/v1/outbound/tel%3A%2B{sender}/requests` with
`Authorization: Bearer {token}` and an `outboundSMSMessageRequest` holding `address`
(`tel:` plus the recipient), `senderAddress`, the optional `senderName` and
`outboundSMSTextMessage.message`. `SmsMessage.To` must be in international format with a
leading `+`, such as `+2250700000000`. `SmsMessage.From` overrides `SenderName`.

HTTP 201 returns success; the resource ID at the end of `resourceURL` is the message ID,
which delivery receipts refer to. `serviceException` and `policyException` IDs (such as
`SVC0004` or `POL0001`) and Orange's numeric error codes are kept in `ErrorCode`; their text is
not copied. 400, 401, 403, 404 and other 4xx are permanent. Code 42 (expired credentials)
discards the token and is transient, without resending the message. Code 53 (too many
requests, on 429 or 403) is a refusal, so it is transient and allows failover. Token failures
happen before any SMS is sent: transient ones (408, 429, 5xx, transport errors and unreadable
token responses) allow failover, while rejected credentials (such as `oauth_401`) are
permanent and do not. 409, any other 429, 408/5xx,
timeouts, ambiguous transport errors, a 3xx and a 201 without a resource ID are reported as
possibly accepted and suppress failover. Headers are redacted and redirects are disabled on
both the token and the SMS client.

See [getting started](https://developer.orange.com/apis/sms/getting-started), the
[API reference](https://developer.orange.com/apis/sms/api-reference), the
[OAuth guide](https://developer.orange.com/tech_guide/2-legged-oauth-2-v3/) and the
[contract verification notes](orange-contract-verification.html). No live sends were performed.

## Advanta Africa {#advanta}

{% include provider-availability.html id="advanta" %}

```csharp
.UseAdvanta("advanta", o =>
{
    o.ApiKey = configuration["Advanta:ApiKey"];
    o.PartnerId = configuration["Advanta:PartnerId"];
    o.Shortcode = "ADVANTA";   // the sender ID or shortcode assigned to the account (case-sensitive)
})
```

Configuration uses `Type = Advanta` with `ApiKey`, `PartnerId` and `Shortcode`. Use the
account's API key, not an app key.

The adapter sends one JSON `POST https://quicksms.advantasms.com/api/services/sendsms` with
`apikey`, `partnerID`, `message`, `shortcode` and `mobile`; Advanta takes the credentials in
the body. `SmsMessage.To` is one number such as `+254700000000`, `254700000000` or
`0700000000`; a leading `+` is removed. Advanta documents GSM-7 messages. `SmsMessage.From`
overrides `Shortcode`.

Advanta reports the result in the body, even with HTTP 200. A single `responses` entry with
`response-code` 200 and a `messageid` (string or integer) returns success. Any other code is
kept in `ErrorCode` and is permanent, for example 1001 (invalid sender ID), 1003 (invalid
mobile number), 1004 (low bulk credits) or 1006 (invalid credentials, returned at the top
level). 1005 and 1007 (system error) and 4090 (internal error) are transient and reported as
possibly accepted. Other 4xx are permanent; 408, 429, 5xx, timeouts, ambiguous transport
errors, a 3xx and unexpected acknowledgements are reported as possibly accepted and suppress
failover. Headers are redacted and redirects are disabled.

See [send SMS](https://developers.advantasms.com/sms-api/send-sms.html),
[response codes](https://developers.advantasms.com/sms-api/codes.html) and the
[contract verification notes](advanta-contract-verification.html). No live sends were performed.

## SMSLeopard

{% include provider-availability.html id="smsleopard" %}

```csharp
.UseSmsLeopard("smsleopard", o =>
{
    o.ApiKey = configuration["SmsLeopard:ApiKey"];
    o.ApiSecret = configuration["SmsLeopard:ApiSecret"];
    o.Source = "MyBrand";   // an assigned sender ID; SMS_Leopard for testing
})
```

Configuration uses `Type = SmsLeopard` with `ApiKey`, `ApiSecret` and `Source`.

The adapter sends one JSON `POST https://api.smsleopard.com/v1/sms/send` with HTTP Basic
authentication (`ApiKey:ApiSecret`) and `source`, `message` and one `destination` number.
`SmsMessage.To` is sent with its country code and without the `+`, as the docs ask, for
example `254700000000`. `SmsMessage.From` overrides `Source`.

The single recipient's `status` decides the result. `queued` with an `id` returns success
with `Queued`. Any other documented status, such as `invalid_phone`, `in_denylist`,
`restricted_send_time` or `airtel_message_length_exceeded`, is kept in `ErrorCode` and is
permanent, both inside an HTTP 201 and in the 400 "no valid recipients" response. Other 400,
401 and 404 responses (insufficient balance, invalid credentials, unknown sender ID) are
permanent with the HTTP status; their messages are not copied. 429 with
`error_code: too_many_requests` and the account-busy 429 (`account_busy`, nothing sent or
charged) are refusals, so they are transient and allow failover. An unknown recipient status,
any other 429, 408/5xx, timeouts, ambiguous transport errors, a 3xx and unexpected
acknowledgements are reported as possibly accepted and suppress failover. Headers are
redacted and redirects are disabled.

See the [SMS API](https://developers.smsleopard.com/sms-api),
[sending a single SMS](https://developers.smsleopard.com/sms-api/how-to-send-sms/send-single-sms)
and the [contract verification notes](smsleopard-contract-verification.html). No live sends
were performed.

## Onfon Media {#onfonmedia}

{% include provider-availability.html id="onfonmedia" %}

```csharp
.UseOnfonMedia("onfon", o =>
{
    o.AccessKey = configuration["Onfon:AccessKey"];
    o.ApiKey = configuration["Onfon:ApiKey"];
    o.ClientId = configuration["Onfon:ClientId"];
    o.SenderId = "MyBrand";   // approved sender ID
})
```

Configuration uses `Type = OnfonMedia` with `AccessKey`, `ApiKey`, `ClientId` and `SenderId`.

The adapter sends one JSON `POST https://api.onfonmedia.co.ke/v1/sms/SendBulkSMS` with the
`AccessKey` header and `SenderId`, `IsUnicode`, `IsFlash` (false), `ApiKey`, `ClientId` and
one `MessageParameters` entry with `Number` and `Text`. `IsUnicode` is set when the text is
not GSM-7. `SmsMessage.To` is sent with its country code and without the `+`, for example
`254703012012`. `SmsMessage.From` overrides `SenderId`.

`ErrorCode` 0 with a `MessageId` for the number returns success. Any other `ErrorCode` is a
permanent failure, even with HTTP 200; Onfon does not publish its error codes, so the code is
kept and the description is not copied. Other 4xx are permanent; 408, 429, 5xx, timeouts,
ambiguous transport errors, a 3xx and unexpected acknowledgements are reported as possibly
accepted and suppress failover. Headers are redacted and redirects are disabled.

See [sending MT SMS](https://www.docs.onfonmedia.co.ke/rest/sms/),
[authentication](https://www.docs.onfonmedia.co.ke/rest/authentication/) and the
[contract verification notes](onfonmedia-contract-verification.html). No live sends were
performed.
