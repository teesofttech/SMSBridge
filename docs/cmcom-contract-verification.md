---
layout: default
title: CM.com contract verification
---

# CM.com contract verification

Reviewed December 3, 2026 for issue #12; no live SMS or real credentials used.

Current official sources:

- [Integration](https://developers.cm.com/messaging/docs/integration): global
  `gw.messaging.cm.com/v1.0/message`, JSON POST and recommended
  `X-CM-PRODUCTTOKEN` header. Body authentication is deprecated. This supersedes
  the issue's legacy endpoint/authentication description.
- [Features](https://developers.cm.com/messaging/docs/shared-features): `messages.msg`,
  `from`, `to[].number`, `body.type/content`, SMS channel filtering, `00` phone
  formatting, and 1–32 alphanumeric references. Demo accounts do not support references.
- [Responses/errors](https://developers.cm.com/messaging/docs/responses-errors-json):
  HTTP 200 can contain rejected messages. Acceptance is asynchronous and distinct
  from delivery. Check `errorCode`, individual `status` and `messageErrorCode`.
- [Official .NET SDK response models](https://github.com/cmdotcom/text-sdk-dotnet/tree/b782e4ca601ef81803443b05ba4e51dd7fd634e6/CM.Text/BusinessMessaging/Model),
  pinned revision `b782e4ca601ef81803443b05ba4e51dd7fd634e6`, corroborate
  `HttpResponseBody` and `ResponseMessageDetail` fields. The SDK's older body
  authentication is not treated as authority over current portal guidance.

The adapter sends exactly one recipient and explicitly restricts allowedChannels
to SMS. It requires the matching single-recipient result, `Accepted`, zero message
and operation codes, and no contradictory returned reference. A generated GUID
without separators is the request's correlation reference, also returned as
`ProviderMessageId`; CM.com's response has no provider-assigned ID field.
Missing reference in demo responses is allowed, but a mismatched reference is ambiguous.

Known documented rejection codes use fixed safe descriptions. Unknown/malformed
successful responses and contradictory acceptance remain ambiguous; all HTTP 429
responses conservatively suppress failover. This is an adapter policy, not a claim
of vendor idempotency. Header redaction and disabled redirects are credential
protections. Tests use the actual registered client with mocked transport.

Current provisioning, sender approval and live delivery remain unverified.

Portal HTML snapshots retrieved December 3, 2026 (mutable URLs; hashes identify
reviewed bytes, not upstream revisions):

| Page | SHA-256 |
| --- | --- |
| Integration | `41d8f89374870d9cf30106d65cf13fa4e5e6da8fdeb66f654b627a95d1e2290f` |
| Features | `278e9afa1b56a81a74985b6f1733552c445f5809a47b2759bed812dd97cdeec2` |
| Responses/errors | `f3e80193b61026e792e5424f5112bc9f4fcc461978e988d2b743dc964bd33928` |
