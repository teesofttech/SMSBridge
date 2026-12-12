---
title: MultiTexter contract verification
layout: default
---

Contract reviewed on 12 December 2026 against the official
[developer page](https://www.multitexter.com/developers) and the
[Postman collection](https://documenter.getpostman.com/view/2209864/TzzGFY4f) it links,
for issue #50. The linked PDF could not be read as text and was not relied on.

The developer page documents `POST https://app.multitexter.com/v2/app/sms` with a JSON
body of `email`, `password`, `message`, `sender_name`, `recipients` (comma-separated) and
`forcednd` (1 to deliver to DND numbers, otherwise 0). The Postman collection shows the same
request as "Using Email" and a separate "Using Token" request to `/v2/app/sendsms` that uses
`Authorization: Bearer` and omits email and password. Issue #50 proposed a configurable path
for these two URLs; because they authenticate differently, the adapter uses the documented
email/password endpoint only. How to obtain a token is not documented.

Field types and length limits are not documented. `forcednd` is sent as the string `"1"`
or `"0"`, matching the issue and the string placeholders in the developer sample. Sender
names are limited locally to 11 characters, the usual sender-ID limit. Recipients are sent
as international digits without `+`, as in the developer example.

Responses use HTTP 200 for success and errors. The documented success body is
`{"status":1,"msgid":"msg_…","units":2,"balance":"…","msg":"Message has been sent successfully"}`.
Documented errors are `status: -2` ("Invalid Email or Password") and `status: -6`
("The Recipient is Invalid or Empty"). Other negative statuses are treated as permanent
rejections because they are explicit refusals, but only when no usable `msgid` is present.
A negative status that carries a message ID is contradictory and keeps acceptance uncertain,
as do other statuses, a success status without a message ID, and non-JSON bodies. Status strings are accepted when numeric.

Rate limits, idempotency, webhooks and HTTP error statuses are not documented, so HTTP
408/429/5xx, timeouts and transport errors other than DNS failure suppress failover.
Credentials travel in the body, which the HTTP client factory does not log, and redirects
are disabled so a redirect cannot repost them. Redirects are not followed, but a 3xx does not prove the request was unprocessed, so it is reported as possibly accepted and suppresses failover.

Tests cover the JSON payload, `forcednd` mapping, local validation, documented success and
errors, unexpected bodies, HTTP and transport failures, cancellation, configuration and
fluent registration, redirect suppression, log contents and failover behaviour.
All provider requests are mocked. No live account or paid SMS requests were used.
