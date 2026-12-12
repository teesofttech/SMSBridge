---
title: The SMS Works contract verification
layout: default
---

Contract reviewed on 12 December 2026 against the official
[developer zone](https://thesmsworks.co.uk/developers), for issue #51. The
[API reference](https://api.thesmsworks.co.uk/docs/api-reference.html) is rendered client-side
and its schemas could not be read; no OpenAPI document is linked.

The send operation is `POST https://api.thesmsworks.co.uk/v1/message/send` with JSON
`sender`, `destination` and `content`. The documented `Authorization` header value is the
JSON Web Token itself ("Your JSON Web Token goes here"), generated in the account's API Key
section; no `Bearer` scheme is shown, so the adapter sends the configured token verbatim
rather than the `Bearer` scheme proposed in issue #51. Tokens are documented as
non-expiring until the key is regenerated.

Senders are alphanumeric without spaces or special characters (4–11 characters in the
parameter table, 3–11 in error 4003) or numeric (up to 15 digits). The adapter accepts 3–11
and leaves the stricter limit to the API. Destinations must not start with `+` or `00`; the
adapter removes `+` from E.164 input and rejects national numbers. Content is limited to
1,280 characters (error 4002). The optional `deliveryreporturl` is mapped from
`DeliveryReportUrl`; `schedule`, `tag`, `ttl`, `validity`, `metadata`, `responseemail` and
`ai` are not exposed.

Sends answer HTTP 201 when successful with "a message ID", but no response body is
documented. The adapter therefore accepts any 2xx with an opaque `messageid` (the field
name used in the message schema) or `messageId`. An optional `status` is mapped using the
documented message statuses: SENT to Sent, DELIVERED to Delivered, REJECTED, EXPIRED or
UNDELIVERABLE to permanent failures, and SCHEDULED, unknown or missing values to Accepted.
A 2xx without a usable message ID is uncertain.
The mapper fixtures are synthetic.

Errors are documented by HTTP status and numeric code: 400 (4001–4010, 4012), 401 (4011),
402 (4021/4022), 403 (4031–4037), 404 (4041) and 500 (5002), with 503/504 during outages.
The error body shape is not documented, so a documented code is read from `code` or
`errorCode` when present and otherwise the HTTP status is used. 4xx responses
other than 408 and 429 are permanent only when they carry no usable message ID; an error
status that includes a message ID is contradictory and keeps acceptance uncertain. 429 and idempotency are not documented, so HTTP 408/429/5xx, timeouts and
transport errors other than DNS failure keep acceptance uncertain and suppress failover.
Redirects are not followed, but a 3xx does not prove the request was unprocessed, so it is reported as possibly accepted and suppresses failover.

Delivery-report webhooks POST the full message object on each status change and are not
signed; webhook parsing is an application responsibility for this outbound implementation.

Tests cover the JSON payload, token header, optional delivery-report URL, local validation,
acknowledgement statuses, documented error codes, unexpected bodies, HTTP and transport
failures, cancellation, configuration and fluent registration, redirect suppression,
header redaction and failover behaviour.
All provider requests are mocked. No live account or paid SMS requests were used.
