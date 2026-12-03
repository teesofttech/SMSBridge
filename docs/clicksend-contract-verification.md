---
layout: default
title: ClickSend contract verification
---

# ClickSend contract verification

Reviewed December 3, 2026 for issue #11. No real credentials or live SMS were used.

- [Official REST documentation](https://developers.clicksend.com/docs): API host,
  Basic username/API-key authentication, application status meanings.
- [Official quickstart](https://developers.clicksend.com/sms-quickstart/?lang=nodejs):
  distinguish operation success from individual-message status; acceptance is queuing.
- [Official C# SDK OpenAPI](https://github.com/ClickSend/clicksend-csharp-v2/blob/2ff6e1bcfe102a6de1397bdf5ea030aab9cf0a4b/api/openapi.yaml),
  revision `2ff6e1bcfe102a6de1397bdf5ea030aab9cf0a4b`.
  Downloaded bytes SHA-256: `81490457f6f47fe8a9b17230ce4eb8e83a2446a2497015951afab8d0d23a9e1d`.

The OpenAPI `POST /v3/sms/send` operation uses Basic authentication and a JSON
`messages` array. The adapter sends one item with `source: sdk`, `from`, `body`,
and an E.164 `to`. Its `send-sms` schema provides `response_code` and
`data.messages`; `sms_send_sms` declares string `message_id`, recipient `to`,
and per-message `status`. A result with `SUCCESS` at both levels and a matching
single recipient is accepted only with a nonblank string ID. This strict local
policy rejects incomplete or contradictory success responses conservatively.

Known documented provider rejections use fixed safe descriptions; raw response
messages are never copied into diagnostics. Future/unknown application statuses
are ambiguous. Every HTTP 429 and duplicate `THROTTLED` outcome remains potentially
accepted as a local duplicate-prevention policy, not an invented vendor guarantee.
Timeouts, server failures and malformed successful responses retain shared
ambiguity handling. No automatic HTTP redirects are allowed, and all logged
headers are redacted. Tests exercise the real registered client with mocked
transport, including redaction and end-to-end HTTP 429 failover suppression.

SDK schemas do not replace live account provisioning or delivery verification.
Sender approval and destination permissions remain the application's responsibility.
