---
title: GatewayAPI contract verification
layout: default
---

Contract reviewed on 12 December 2026 against the official
[Mobile Messaging overview](https://gatewayapi.com/docs/message/overview/),
[OpenAPI schema](https://messaging.gatewayapi.com/openapi.json), and
[migration guide](https://gatewayapi.com/docs/message/migration/).
The schema reviewed in this session identifies version `2026.12.10-1909`.

The requested scope was explicitly revised from issue #46's deprecated legacy
REST API to the current Messaging API. The send operation is
`POST /mobile/single`, with `Authorization: Token {ApiToken}`. The overview's
prose calls this an Authentication header, but its HTTP example and the schema
both specify Authorization; the adapter follows those concrete contracts.
The supported hosts are `messaging.gatewayapi.com` and `messaging.gatewayapi.eu`.
Credentials must match the account's platform.

The minimal request has `sender`, `message`, and integer `recipient`.
The schema specifies sender string length 3–18, message length up to 39,015,
and a recipient greater than 1000 and at most 999999999999999. SMS destination
sender restrictions are narrower than the API string constraint, commonly 11
alphanumeric or 15 numeric characters. Message lengths count Unicode scalar
values, avoiding rejection merely because a character uses two UTF-16 code units.

A successful submission returns HTTP 202 and an object with `msg_id`, numeric
`recipient`, and nullable `reference`. The documented example supplies the mapper
test fixture. Returned recipients must match the submitted recipient. IDs remain
opaque strings and are not restricted to today's ULID format. Optional metadata
`GatewayApi.Reference` maps to `reference`, supporting application webhook
correlation without asserting idempotency.

The overview documents 400 parsing errors, 403 authentication failures, 422
validation errors and 500 server failures. The schema's 422 envelope includes
`detail` entries with `input`, `msg` and context; these may expose credentials,
message content or destinations and are never copied into result diagnostics.
Error-envelope tests are synthetic examples based on that schema. Unexpected
responses and server/transport uncertainty must not trigger duplicate sends.
429 resubmission semantics are not documented, so it also retains uncertainty.
Unsupported response charsets preserve HTTP classification.

Encoding is automatic. Per-message callback URLs, legacy integer IDs, upfront
credit rejection and polling do not belong to this API. Webhooks are configured
on the account; insufficient credit can generate REJECTED after acceptance.
The API can choose SMS or RCS; SMS-only transport is not promised by this adapter.
Webhook parsing, signature verification and delivery state storage remain
application responsibilities for this outbound implementation.

Tests cover JSON payloads, Token authentication, both hosts, optional references,
Unicode length, local validation, acknowledgements, malformed responses, HTTP
and transport failures, cancellation, charset handling, configuration/DI,
redirect suppression, header redaction and suppression of unsafe failover.
All provider requests are mocked. No live account or paid SMS requests were used.
