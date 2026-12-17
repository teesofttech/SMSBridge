---
title: SMSLeopard contract verification
layout: default
---

Contract reviewed on 17 December 2026 against the SMSLeopard docs for the
[SMS API](https://developers.smsleopard.com/sms-api),
[sending a single SMS](https://developers.smsleopard.com/sms-api/how-to-send-sms/send-single-sms),
[header authorization](https://developers.smsleopard.com/authentication/header-authorization)
and the error pages for invalid credentials, insufficient balance, invalid sender ID and
invalid number, for issue #108.

Sends use `POST https://api.smsleopard.com/v1/sms/send` with
`Authorization: Basic base64(api_key:api_secret)` and a JSON body with `source` (an assigned
sender ID, case-insensitive), `message` and `destination` (an array of `{ number }`). The
docs show numbers as `254700000000`, `+254700000000` and `07…`, and the GET page says not to
include the plus sign, so the adapter sends one number of digits with its country code.

An accepted send returns HTTP 201 with `success`, a summary `message` and `recipients`
entries of `{ id, cost, number, status }`. Only `queued` recipients are sent; that
recipient's `id` is used as the message ID and the status maps to `Queued`. Other statuses
are `invalid_phone`, `in_denylist`, `restricted_send_time`, `unresolvable_variables`,
`airtel_message_length_exceeded` and `failed`, with an empty `id`; they are kept in
`ErrorCode` and are permanent. Any other status does not confirm a refusal, so it is
reported as possibly accepted. When no recipient is queued the response is 400
`"no valid recipients"` with the same list, mapped the same way.

Other errors use `{ success: false, message, recipients: [] }`: 401 (missing or invalid
credentials), 400 (insufficient balance, missing sender or recipients), 404 (sender ID not
assigned) and 500 (a server problem while checking credentials). The message is free text
that can include balances, so only the HTTP status is kept. The 429 limit (30 send requests
per second per API key) returns `{ error_code: "too_many_requests", error_message,
status_code }`, which is a transient refusal. The account-busy 429
`{ success: false, message: "Account busy, please retry the request.", recipients: [] }` says
nothing was sent or charged, so it is also a transient refusal (`account_busy`). A 429 without
either body may come from a gateway and is reported as possibly accepted. 408, 5xx and transport errors other than DNS failure
are reported as possibly accepted. Redirects are not followed, and a 3xx is reported as
possibly accepted.

The docs do not describe idempotency or duplicate handling.

Tests cover the JSON body, Basic authentication, number validation, the queued recipient,
rejected recipients inside a 201 and a 400, documented errors, rate limiting, HTTP failures,
configuration and fluent registration, redirect suppression, header redaction and failover
behaviour. All provider requests are mocked. No live account or paid SMS requests were used.
