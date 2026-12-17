---
title: Advanta Africa contract verification
layout: default
---

Contract reviewed on 17 December 2026 against the Advanta Africa developer docs for
[getting started](https://developers.advantasms.com/get-started.html),
[send SMS](https://developers.advantasms.com/sms-api/send-sms.html),
[response codes](https://developers.advantasms.com/sms-api/codes.html) and
[common errors](https://developers.advantasms.com/sms-api/common-errors.html), for issue #105.

The getting started page gives the base URL `https://quicksms.advantasms.com`. Single
sends use `POST /api/services/sendsms` with `Content-Type: application/json` and the body
`{ apikey, partnerID, message, shortcode, mobile }`; there is no authentication header. The
docs show Kenyan numbers as `254xxxxxxxx` or `07xxxxxxxx`; the adapter sends one number of
digits and removes a leading `+`. Messages are GSM-7. The shortcode is the sender ID assigned
to the account and is case-sensitive.

A send returns `{ "responses": [ { "response-code", "response-description", "mobile",
"messageid", "networkid" } ] }`. The docs show `messageid` quoted but note that it is an
integer for this API, so both forms are read. `response-code` 200 with a `messageid` is
accepted. Request-wide errors are a top-level `{ "response-code", "response-description" }`
object, for example 1006 for invalid credentials.

The documented codes are 200 (success), 1001 (invalid sender ID), 1002 (network not
allowed), 1003 (invalid mobile number), 1004 (low bulk credits), 1005 and 1007 (system
error), 1006 (invalid credentials), 1008 (no delivery report), 1009 and 1010 (unsupported
data or request type), 1012 and 1104 (too many messages or contacts), 4090 (internal error,
try again after 5 minutes), 4091 (no partner ID), 4092 (no API key) and 4093 (details not
found). The code is kept in `ErrorCode` and the description is not copied. 1005, 1007 and
4090 do not say whether the message was queued, so they are transient and possibly
accepted; the other codes are permanent.

The docs do not document HTTP statuses, rate limits or duplicate handling. Other 4xx are
permanent; 408, 429, 5xx and transport errors other than DNS failure are reported as possibly
accepted. Redirects are not followed, and a 3xx is reported as possibly accepted.

Tests cover the JSON body, number formats, documented success, per-recipient and request-wide
codes, HTTP failures, configuration and fluent registration, redirect suppression, header
redaction and failover behaviour. All provider requests are mocked. No live account or paid
SMS requests were used.
