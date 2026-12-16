---
title: Eudor contract verification
layout: default
---

Contract reviewed on 16 December 2026 against the
[Eudor Bulk SMS API documentation v1.1](https://www.eudorng.com/docs/eudor-bulk-sms-api.pdf)
(October 2026), for issue #97.

The API host is "shared with you during integration", so `BaseUrl` is a required setting
and must be HTTPS. A trailing `/v1` is removed because the adapter appends `/v1/sms/send`. Requests authenticate with `Authorization: Bearer YOUR_API_KEY`; keys do
not expire but can be revoked. IP whitelisting can be enabled during onboarding.

The adapter uses section 2, "Send transactional SMS — single recipient":
`POST /v1/sms/send` with a JSON body. Transactional messages reach numbers on DND. The bulk
(`/v1/sms/bulk`) and promotional (`/v1/sms/promotional`) operations are not used.

Required fields are `ref_id` (unique per request, at most 15 characters; reuse returns 409),
`sender_id` (approved and pre-registered), `recipient` (international format, `+` optional)
and `message`. Optional fields are `telco` (left out so the platform detects the network),
`unicode`, `schedule` and `delivery_report` (default true). The adapter generates a random
15-character hexadecimal `ref_id` for every request, sets `unicode` when the text is outside
the GSM-7 alphabet (the docs call out symbols such as ₦), and omits `schedule`, `telco` and
`delivery_report`.

The sample response is HTTP 200 with `ref_id`, `request_id`, `status` (`success`, `failed`
or `error`), `message_count`, `recipient_count` and `units`. `request_id` is the ID for
status queries and delivery reports, so it is used as the message ID. `failed` and `error`
are permanent failures.

Errors are HTTP 400 (bad request), 401 (invalid key or non-whitelisted IP), 409 (duplicate
`ref_id`), 429 (rate limit, with `X-RateLimit-Limit` and `X-RateLimit-Remaining`) and 500.
The error body is `{ error, error_description }`; the `error` token (such as
`invalid_recipient`) is kept in `ErrorCode` and the description, which echoes the
recipient, is not copied. 400 and 401 are permanent. A 429 with Eudor's error body is a refusal, so it is
transient and allows failover; a 429 without it may come from a gateway, so it is transient
and reported as possibly accepted. Because every request gets a new `ref_id`, a 409 means an earlier request
with that reference may have been accepted, so it is reported as possibly accepted. 408,
5xx, timeouts and transport errors other than DNS failure suppress failover. Redirects are
not followed, and a 3xx is reported as possibly accepted.

Delivery reports arrive by webhook (configured during onboarding) or by polling
`GET /v1/sms/report/{request_id}`; both are application responsibilities.

Tests cover the JSON body, Bearer authentication, provisioned hosts, unique references, the
Unicode flag, documented success and errors, HTTP and transport failures, cancellation,
configuration and fluent registration, redirect suppression, header redaction and failover
behaviour. All provider requests are mocked. No live account or paid SMS requests were used.
