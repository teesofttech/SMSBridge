---
title: Sendozi contract verification
layout: default
---

Contract reviewed on 16 December 2026 against the Sendozi docs for the
[SMS API](https://sendozi.com/docs/sms-api),
[authentication](https://sendozi.com/docs/authentication),
[errors](https://sendozi.com/docs/errors) and
[rate limits](https://sendozi.com/docs/rate-limits), for issue #98.

The base URL is `https://api.sendozi.com` with no separate sandbox host; `sk_test_` keys use
the sandbox and `sk_live_` keys send live. The operation is `POST /v1/sms/send` with a JSON
body. Requests authenticate with `Authorization: Bearer {key}` (`X-API-Key` is equivalent);
the key needs the `messages:send` scope.

The body needs `sender` (spelt exactly as approved, up to 11 characters), `recipient`,
`message` and `route` (`promotional` or `transactional`, with no default). Recipients must
be Nigerian mobile numbers on the 070, 071, 080, 081, 090 or 091 ranges; 0700 and 0800
numbers and international numbers are invalid. The adapter validates this locally and sends
`+234…`. Messages are limited to 1000 GSM-7 or 469 Unicode characters; longer messages are
rejected by Sendozi rather than truncated. Transactional sends require an `Idempotency-Key`
(recommended on every send), so the adapter sends a fresh key with every request.

An accepted send returns HTTP 202 with `success: true` and `data` describing the batch
(`batch_id`, `status: "queued"`, counts and costs). `data.message_id` is present when exactly
one recipient was accepted, and is used as the message ID. Without it, `accepted_count: 0`
means the only recipient was suppressed, DND-skipped or invalid inside the batch, which is a
permanent `recipient_not_accepted` failure; any other batch without a `message_id` is
reported as possibly accepted and keeps the `batch_id`. `queued` maps to `Queued`. Live promotional sends outside 08:30 to 19:30 WAT are
queued until the window opens.

Errors use `{ success: false, error: { code, message, resolution }, request_id }` and the
docs say to branch on the stable `code`, which is kept in `ErrorCode`; messages are not
copied. Documented refusals include `invalid_request`, `invalid_recipient`, `recipient_dnd`,
`message_policy_violation` (400), `unauthorized` and `api_key_expired` (401),
`insufficient_balance`, `sender_id_not_approved`, `kyc_required` (403) and
`payload_too_large` (413); these are permanent. `rate_limit_exceeded` (429, with
`Retry-After`; 300 send requests per minute per workspace) is transient and allows failover;
a 429 without that code may come from a gateway, so it is transient and possibly accepted.
`idempotency_conflict` (409) means the key was used by a request that may have been
accepted, so it is reported as possibly accepted. 5xx (`queue_unavailable`,
`wallet_unavailable`, `provider_not_configured`, `internal_error`), 408, timeouts and
transport errors other than DNS failure suppress failover. Redirects are not followed, and
a 3xx is reported as possibly accepted.

The docs do not show a single-recipient response example or the error returned for a sender
longer than 11 characters; the adapter rejects such senders locally.

Tests cover the JSON body, Bearer authentication, idempotency keys, routes, Nigerian number
validation, documented success and errors, rate limiting, HTTP and transport failures,
cancellation, configuration and fluent registration, redirect suppression, header redaction
and failover behaviour. All provider requests are mocked. No live account or paid SMS
requests were used.
