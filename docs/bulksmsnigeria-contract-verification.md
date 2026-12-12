---
title: BulkSMSNigeria contract verification
layout: default
---

Contract reviewed on 12 December 2026 against the official
[API reference](https://www.bulksmsnigeria.com/api) and its linked
[code examples](https://www.bulksmsnigeria.com/api/code-examples), for issue #49.
The main reference is treated as authoritative where the two pages disagree.

The recommended send operation is `POST https://www.bulksmsnigeria.com/api/v2/sms`;
the sandbox is `https://www.bulksmsnigeria.com/api/sandbox/v2/sms`, uses the same token,
simulates delivery and never charges. `Authorization: Bearer {token}` is the recommended
authentication; the query-string and body token alternatives are not used. The JSON body
has `from` (at most 11 characters), `to`, `body` (up to 1,530 characters), and optional
`gateway` (`direct-refund` default, `international`, `corporate`, `direct-corporate`, `otp`),
`unicode` and `callback_url`. `dual-backup` appears only in a code-example docstring and
is rejected. `to` accepts comma-separated numbers; the adapter sends exactly one.

With `unicode` false, the default, the reference's billing notes state that curly quotes,
dashes and accented letters are converted to plain equivalents and emoji are removed. This
includes accented letters that GSM-7 could carry, such as `é`, so the adapter sets
`unicode: true` whenever the body contains any non-ASCII character, preserving the text at
Unicode pricing.

The documented success shape is `status: "success"`, `code: "BSNG-0000"` and a `data`
object with `message_id`, `cost`, `currency`, `recipients_count`, `gateway_used`, `unicode`
and `page_count`; the success HTTP status is not stated (examples imply 200). The code
examples show `data.id` without a `code`; both are accepted, and a non-success `code` on
a "success" response is treated as contradictory and uncertain.

Errors use `status: "error"` with a `BSNG-xxxx` code and "a matching HTTP status", and the
reference states none of them send or charge. Documented codes include BSNG-2002 and
BSNG-2013 (422), BSNG-2012 duplicate within one minute (409), BSNG-2011 (403) and
BSNG-3000 (402). The code examples' unofficial map adds authentication (BSNG-1000, 401),
validation, server (BSNG-4000/4001/5000/5001) and rate-limit (BSNG-4003, 429) codes.
Redirects are not followed, but a 3xx does not prove the request was unprocessed, so it is reported as possibly accepted and suppresses failover. Documented 4xx/5xx envelopes are permanent failures carrying the code, except rate limiting, which
is transient and allows failover because nothing was sent, and BSNG-2012, which implies an
identical message was already sent and is therefore reported as possibly accepted.
Gateway names are matched case-insensitively and sent in lowercase. Server errors, HTTP 408/429/5xx
without an envelope, timeouts and unexpected acknowledgements keep acceptance uncertain.
The production rate limit is not documented; the sandbox allows 120 requests per minute.

Delivery-report webhooks are JSON POSTs per recipient with `message_id`, `recipient`,
`delivery_status`, `customer_reference` and `callback_url`, retried up to three times and
not signed; the reference requires HTTPS, so `CallbackUrl` must be HTTPS. Callback parsing
is an application responsibility. `customer_reference` and `schedule_time` are not in the
parameter table and are not sent.

Tests cover JSON payloads, Bearer authentication, both endpoints, optional fields, unicode
opt-in, local validation, documented and unexpected acknowledgements, error envelopes,
HTTP and transport failures, cancellation, configuration and fluent registration, redirect
suppression, header redaction and failover behaviour. Error envelopes are synthetic.
All provider requests are mocked. No live account or paid SMS requests were used.
