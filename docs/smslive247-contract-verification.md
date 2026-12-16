---
title: SMSLive247 contract verification
layout: default
---

Contract reviewed on 16 December 2026 against the SMSLive247 v5 reference pages for the
[introduction](https://smslive247api.readme.io/v5.0/reference/introduction),
[authentication](https://smslive247api.readme.io/v5.0/reference/authentication),
[send SMS](https://smslive247api.readme.io/v5.0/reference/smsmessagesend) and
[errors](https://smslive247api.readme.io/v5.0/reference/errors), for issue #95.

The operation is `POST https://api.smslive247.com/api/v5/sms` ("Send sms to a single mobile
number") with a JSON body. Requests authenticate with `Authorization: Bearer {secret key}`,
using the Developer API Key from the dashboard; requests without it fail with 401. No login
call is needed for sending.

The `SmsMessageRequest` schema requires `senderID`, `messageText` and `phoneNumber`, and
allows optional `deliveryTime` and `routeID`, which the adapter omits. The phone number
format, sender ID rules and message length are not documented, so the adapter sends the
international digits without `+` and only rejects blank or whitespace-padded senders.

A successful send returns HTTP 200 with `SmsMessageResponse`: `batchID`, `messageID`,
`senderID`, `messageText`, `phoneNumber`, `dateSubmitted`, `creditsCharged` and `reports`.
No example is published. The introduction says results are carried in a `data` key, but the
send schema has no envelope, so `messageID` is read from `data` when present and from the
top level otherwise. `messageID` is used as the message ID; a numeric value is read as its digits.

Errors use `{ code, message, errors: [{ field, message }] }`. Only 401 is documented
specifically; no insufficient-credit, invalid-number or rate-limit responses are published.
4xx responses are permanent and reported with the HTTP status. Because no rate-limit refusal
is documented, 429 is treated like 408 and 5xx: possibly accepted, transient, and failover
is suppressed. Redirects are not followed, and a 3xx is reported as possibly accepted.

Tests cover the JSON body, Bearer authentication, documented and `data`-wrapped responses,
error and malformed bodies, HTTP and transport failures, cancellation, configuration and
fluent registration, redirect suppression, header redaction and failover behaviour.
All provider requests are mocked. No live account or paid SMS requests were used.
