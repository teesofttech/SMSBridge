---
title: 46elks contract verification
layout: default
---

Contract reviewed on 12 December 2026 against the official
[Send SMS](https://46elks.com/docs/send-sms) and
[SMS delivery reports](https://46elks.com/docs/sms-delivery-reports) pages,
for issue #48.

The send operation is `POST https://api.46elks.com/a1/sms` with a
URL-encoded UTF-8 form body. The documentation's examples authenticate with
HTTP Basic auth using the API username and password; the prose does not name the
scheme. Required fields are `from`, `to` (E.164) and `message`. Optional fields
are `whendelivered`, `dryrun`, `flashsms` and `dontlog`; only `whendelivered` is
mapped, from `CallbackUrl`.

`from` is either a text sender ID ("may start with a letter and contain
numbers", at most 11 characters of A-Z, a-z, 0-9) or an E.164 number. The
adapter requires a leading letter for text sender IDs so that digit-only values
must be written as E.164. Recipients must be E.164 (`+`, a non-zero digit, at
most 15 digits); other forms are rejected locally without a request.

The documented response example supplies the mapper fixture. Its fields include
`id`, `status`, `from`, `to`, `message`, `parts`, `cost` (in 1/10000 of the
account currency) and `created`. The documented status values are `created`,
`sent`, `failed` and `delivered`; the docs do not say which can appear in the
creation response, so all four are handled. The success HTTP status is not
stated (the PHP sample implies 200), so any 2xx with a valid `id` and known
status is accepted. IDs are treated as opaque tokens of letters, digits, `-` and
`_`, at most 128 characters.

The documentation describes no error status codes, no error body format, no
HTTP 429 behaviour and no idempotency or retry guidance. It states a default
throughput of 100 SMS per minute per account, with excess messages queued. The
adapter therefore treats 4xx other than 408/429 as permanent and never copies
error bodies, which may echo credentials or message content. HTTP 408/429/5xx,
timeouts, transport errors other than DNS failure and unexpected
acknowledgements keep acceptance uncertain and suppress failover. Redirects are not followed, but a 3xx does not prove the request was unprocessed, so it is reported as possibly accepted and suppresses failover. The error
envelopes in tests are synthetic.

Delivery reports are form-encoded POSTs with `id`, `status` (`sent`,
`delivered` or `failed`) and, when delivered, `delivered`. 46elks retries a
callback for at least 6 hours unless it receives HTTP 200-204. Callback URLs
may embed Basic auth credentials and are only sent in the request body, which
the factory does not log. Webhook parsing remains an application
responsibility for this outbound implementation.

Tests cover form fields with and without a callback, Basic authentication,
sender override, local validation, documented and unexpected acknowledgements,
plain-text and malformed responses, HTTP and transport failures, cancellation,
charset handling, configuration and fluent registration, redirect suppression,
header redaction and suppression of unsafe failover.
All provider requests are mocked. No live account or paid SMS requests were used.
