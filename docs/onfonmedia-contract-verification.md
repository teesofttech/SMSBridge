---
title: Onfon Media contract verification
layout: default
---

Contract reviewed on 17 December 2026 against the Onfon Media docs for
[sending MT SMS](https://www.docs.onfonmedia.co.ke/rest/sms/) and
[authentication](https://www.docs.onfonmedia.co.ke/rest/authentication/), for issue #109.
The docs site served an expired TLS certificate on that date; the pages were read without
certificate validation. The adapter always validates certificates.

Sends use `POST https://api.onfonmedia.co.ke/v1/sms/SendBulkSMS` with
`Content-Type: application/json` and the `AccessKey` header, which Onfon issues and which
does not expire. The body holds `SenderId` (approved sender ID), `IsUnicode`, `IsFlash`,
`MessageParameters` (an array of `{ Number, Text }`), `ApiKey` and `ClientId`; the optional
`ScheduleDateTime` is not sent. The examples show numbers as `254703012012`, so the adapter
sends one number of digits with its country code. `IsUnicode` is set when the text is not
GSM-7, and `IsFlash` is false.

The documented success response is `{ "ErrorCode": 0, "ErrorDescription": "Success",
"Data": [ { "MobileNumber", "MessageId" } ] }`. With one number, that entry's `MessageId` is
the message ID.

The docs do not list error codes or HTTP statuses. Because `ErrorCode` 0 is the documented
success, any other `ErrorCode` is treated as a permanent refusal, even with HTTP 200; the
code is kept and `ErrorDescription` is not copied. Other 4xx are permanent; 408, 429, 5xx
and transport errors other than DNS failure are reported as possibly accepted. Redirects are
not followed, and a 3xx is reported as possibly accepted. Rate limits and duplicate handling
are not documented.

Tests cover the JSON body, the AccessKey header, Unicode detection, number validation,
documented success, non-zero error codes, HTTP failures, configuration and fluent
registration, redirect suppression, header redaction and failover behaviour. All provider
requests are mocked. No live account or paid SMS requests were used.
