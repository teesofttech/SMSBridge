---
title: Sendchamp contract verification
layout: default
---

Contract reviewed on 12 December 2026 against the Sendchamp API reference pages for
[Send SMS](https://sendchamp.readme.io/reference/send-sms-api),
[API structure](https://sendchamp.readme.io/reference/api-structure),
[authentication](https://sendchamp.readme.io/reference/authentication),
[error codes](https://sendchamp.readme.io/reference/error-codes-1),
[SMS statuses](https://sendchamp.readme.io/reference/sms-status) and
[webhooks](https://sendchamp.readme.io/reference/webhook), for issue #55.

The live base URL is `https://api.sendchamp.com/api/v1` and the operation is
`POST /sms/send` with a JSON body. Requests authenticate with
`Authorization: Bearer {your-token}`, using the dashboard's Public/Access key. No sandbox
host is documented.

The schema requires `to`, `message`, `sender_name` and `route`. `to` is an array of
international numbers without `+` (for example `23490126727`); the adapter sends an array
with one number. `sender_name` must be approved on the dashboard or be `Sendchamp`; no
length rule is documented, so only blank or whitespace-padded values are rejected locally.
`route` is one of `dnd`, `non_dnd` or `international`; issue #55 did not include it, so
`Route` was added with a default of `non_dnd`.

A successful send returns HTTP 200 with `status: "success"` and `data` containing `id`,
`phone_number`, `reference` (the same value in the example) and `status: "processing"`.
`data.id` is used as the message ID because the status endpoint takes it. The SMS status
list (SENT, DELIVERED, PENDING, FAILED, LOW FUNDS, REJECTED, EXPIRED) does not include
`processing`, so unknown in-flight values are treated as acceptance; FAILED, LOW FUNDS,
REJECTED and EXPIRED are permanent failures.

The documented 400 example uses `status: "failed"`; the documented 403 "insufficient funds"
example is not valid JSON, so classification relies on the HTTP status. 400, 401, 403, 404
and 405 are permanent. 429 is documented as "You have maxed your number of API calls for
the provided time window", a refusal, so it is transient and allows failover. 5xx,
timeouts and transport errors other than DNS failure suppress failover because no
idempotency is documented.

Redirects are not followed, but a 3xx does not prove the request was unprocessed, so it is
reported as possibly accepted and suppresses failover.

Webhooks configured on the dashboard report `status`, `sms_uid` and `reference`; webhook
handling is an application responsibility.

Tests cover the JSON body, Bearer authentication, routes, documented success and statuses,
documented and malformed error bodies, HTTP and transport failures, cancellation,
configuration and fluent registration, redirect suppression, header redaction and failover
behaviour.
All provider requests are mocked. No live account or paid SMS requests were used.
