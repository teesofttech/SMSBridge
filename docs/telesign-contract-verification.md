---
title: Telesign contract verification
layout: default
---

Contract reviewed on 12 December 2026 against Telesign's
[Send an SMS message](https://developer.telesign.com/enterprise/reference/sendsms) reference,
[authentication](https://developer.telesign.com/enterprise/docs/authentication),
[transaction callback](https://developer.telesign.com/enterprise/docs/transaction-callback-service)
and [status and error codes](https://developer.telesign.com/enterprise/docs/all-status-and-error-codes)
pages, for issue #54.

The operation is `POST https://rest-ww.telesign.com/v1/messaging`, accepting only
`application/x-www-form-urlencoded`. Required parameters are `phone_number` (country code
included, no special characters), `message` (up to 1,600 characters) and `message_type`
(`OTP`, `ARN` or `MKT`). `sender_id`, `external_id`, `callback_url`,
`account_lifecycle_event` and the India DLT fields are not exposed; custom sender IDs must
be enabled by Telesign Support.

The reference lists "Basic (easiest to implement) or Digest" authentication. Issue #54
asked for request signing. The adapter uses the documented Basic method: base64 of the
UTF-8 `CustomerID:APIKey`, with the API key used as provided. The Digest scheme was not
implemented because the published string-to-sign template and its worked example disagree
on separators and spacing, and the encoding step is ambiguous; an incorrect signature would
fail every send with error 10008.

A successful request returns HTTP 200 with `reference_id` and `status.code` 290 ("Message
in progress"). Telesign recommends coding against `status.code` rather than the HTTP
status. In-progress and delivered codes (290, 292, 295, 203, 200) are acceptance; final
transaction failures (207, 210, 211, 220, 221, 222, 231, 237, 238 and 500–521) are
failures, with 210, 503 and 505 marked transient. 250, 251, 599 and undocumented codes do not confirm an outcome; they are
uncertain but keep the `reference_id` for reconciliation.

Errors carry `reference_id` and `status.code`: 400 with 11xxx/12xxx parameter codes, 401
with 10xxx authentication codes, 429 with 10019 (rate limit, transient, not sent) or 10020
(hard cap), and 500 with 10000 ("System Unavailable"), which keeps acceptance uncertain.
Because error bodies include a `reference_id`, it is not treated as evidence of acceptance
and is not returned as the message ID for rejections.
No idempotency key is documented (`external_id` is only echoed), so HTTP 408/429/5xx,
timeouts and transport errors other than DNS failure suppress failover.

Redirects are not followed, but a 3xx does not prove the request was unprocessed, so it is
reported as possibly accepted and suppresses failover.

Delivery callbacks are JSON POSTs with `reference_id` and `status`; callback handling is an
application responsibility.

Tests cover the form body, Basic authentication, message types, documented status and error
codes, unexpected replies, HTTP and transport failures, cancellation, configuration and
fluent registration, redirect suppression, header redaction and failover behaviour.
All provider requests are mocked. No live account or paid SMS requests were used.
