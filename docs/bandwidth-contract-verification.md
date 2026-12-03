---
layout: default
title: Bandwidth contract verification
---

# Bandwidth contract verification

Reviewed December 3, 2026 for [PR #217](https://github.com/teesofttech/SMSBridge/pull/217),
which implements [issue #10](https://github.com/teesofttech/SMSBridge/issues/10).
The initial adapter used legacy Basic authentication, which conflicts with the
current portal's OAuth contract. The OAuth follow-up replaces those settings
with client credentials, token acquisition/renewal and Bearer authentication.
Mocked tests verify adapter behavior, not live API compatibility. No live SMS
or real credentials were used.

## Sources and exact snapshots

- [Official C# SDK OpenAPI](https://github.com/Bandwidth/csharp-sdk/blob/e72dda62cdf57701b833b239c2ba5cd093237626/bandwidth.json),
  repository `Bandwidth/csharp-sdk`, revision
  `e72dda62cdf57701b833b239c2ba5cd093237626` (November 25, 2026; current
  `main` when checked). `bandwidth.json` SHA-256:
  `a0573ec3f26803a51370b77c0521ad88ddb613bf9a38c7e78c074838f169a765`.
- [Portal OpenAPI](https://dev.bandwidth.com/spec/messaging.yml), Messaging
  `4.3.0`, linked by the [official API reference](https://dev.bandwidth.com/apis/messaging-apis/messaging/).
  Retrieved December 3, 2026. SHA-256:
  `78705b78af75be88e6c29f3a3a7b9497bc2d740db0a1854415a88e9f41664596`.
  This URL is mutable; the hash identifies the reviewed bytes, not an upstream commit.
- Portal guides: [send messages](https://dev.bandwidth.com/docs/messaging/createMessage/),
  [errors](https://dev.bandwidth.com/docs/messaging/errors/), and
  [credential management](https://dev.bandwidth.com/docs/account/credentials/management/).

## Contract comparison

| Item | Pinned SDK OpenAPI | Current portal | Adapter assessment |
| --- | --- | --- | --- |
| Endpoint | `POST /users/{accountId}/messages`, Messaging V2 server | Same endpoint and `https://messaging.bandwidth.com/api/v2` server | Matches |
| JSON request | `messageRequest`: required `applicationId`, `to`, `from`; `to` is an E.164 array; `text` maximum 2048 | Same required fields and text limit | Immediate single-recipient SMS subset; nonblank text required locally |
| Sender | E.164 telephone number | Also supports alphanumeric sender IDs | Adapter intentionally supports E.164 only |
| Acceptance | `202`, JSON `message`, string `id` | Same; send guide shows `id` in response | Adapter additionally requires a nonblank ID and rejects conflicting error fields; acceptance is not delivery |
| Errors | `400/401/403/404/415/429/500`; `type`, `description`; `400` can have `fieldErrors` | Same plus `405/406` | Known errors use safe fixed descriptions; unknown statuses use shared fallback |
| Authentication | Global `security: [{ Basic: [] }]`; HTTP Basic scheme | Global `security: [{ OAuth2: [] }]`; client credentials flow | Uses current portal OAuth contract; SDK snapshot is historical evidence only |

SDK JSON pointers: `/paths/~1users~1{accountId}~1messages/post`,
`/components/requestBodies/createMessageRequest`,
`/components/responses/createMessageResponse`, `/components/schemas/messageRequest`,
`/components/schemas/message`, `/components/schemas/messagingRequestError`,
`/components/schemas/createMessageRequestError`, `/security`, and
`/components/securitySchemes/Basic`.
Portal equivalents use the same operation/schema names, with `messageText`
for the text constraint and `OAuth2` for the security scheme.

The credential guide states that legacy API users were decommissioned on
December 2, 2026. Some portal prose and generated samples still mention Basic,
but these conflict with the portal security schema and migration notice.
Do not infer ongoing Basic messaging support from those examples or the SDK snapshot.
The adapter now implements OAuth from the current portal and credential guide.
Account access, number provisioning and actual delivery remain unverified.

## OAuth follow-up

The current [credential guide](https://dev.bandwidth.com/docs/account/credentials/management/)
and [migration guide](https://dev.bandwidth.com/docs/account/credentials/migration/)
document a Basic-authenticated token request using API `ClientId:ClientSecret`
at `POST https://api.bandwidth.com/api/v1/oauth2/token`, with form-encoded
`grant_type=client_credentials`. The response provides `access_token`,
`token_type: Bearer` and numeric `expires_in`. Messaging receives the Bearer
token, never the client secret. OAuth requires the 7-digit account ID.

The adapter caches tokens per provider, uses a monotonic lifetime starting
before token acquisition, and renews 10 seconds before expiry. Concurrent
requests share successful acquisition; cancellation propagates to the caller.
Responses without a usable token, Bearer type or lifetime exceeding the renewal
margin fail safely before SMS submission. Header token syntax follows
[RFC 6750 section 2.1](https://www.rfc-editor.org/rfc/rfc6750#section-2.1).
Both the OAuth and messaging named clients disable redirects and redact headers.

Transient token failures are safe for configured failover because no SMS request
has been made. Credential rejection is non-transient. Messaging HTTP 401 clears
the cached token for the next explicit send; the current submission is never
automatically replayed. The unreleased `Username`/`Password` options are replaced
by `ClientId`/`ClientSecret`; these require newly issued API credentials, not
renamed legacy credentials. Credentialed compatibility remains unverified.

## HTTP 429, logging and redirect policy

The current error guide says Bandwidth-generated HTTP 4xx/5xx errors do not
send or bill a message; it describes 429 as rate limiting. The OpenAPI 429
response only declares an error schema. The adapter deliberately suppresses
failover for **all** 429 responses, including empty, malformed, intermediary and
contradictory payloads whose origin/outcome cannot be established. This is a
local duplicate-prevention policy, not a claim that Bandwidth documents acceptance
on 429. Server errors and timeouts retain the shared conservative policy too.

Disabling automatic HTTP redirects and redacting logged headers are local
credential protections, not inferred Bandwidth contract requirements.

## Regression evidence

`BandwidthHttpClientTests` uses the real DI registration, factory logging
pipeline, provider, mapper, router and `ISmsClient`, replacing only HTTP transport
with in-memory fixtures. It covers:

- Fluent and configuration registration: actual primary handler has
  `AllowAutoRedirect = false` without replacing that handler in the inspection test.
- Trace logging on 202 and 429: Basic client credentials reach only the token
  endpoint, Bearer tokens reach messaging, Authorization is visibly redacted,
  and client ID/secret/Base64 credentials, tokens, recipient and message body
  are absent from logs. A permissive host logging setting ensures
  the provider's explicit redaction is exercised instead of relying on defaults.
- Six 429 payloads: one primary request, transient/ambiguous result and zero
  fallback requests (including unmatched requests). A DNS failure positive
  control proves configured failover actually works.
- Token failure integration tests prove transient authentication failures can
  fail over before SMS submission while invalid credentials do not.
- `BandwidthOAuthTests` covers token reuse and renewal, concurrent sends,
  cancellation, malformed/authentication/transport failures, acquisition latency,
  refresh recovery and invalidation after messaging 401 without replay.

These are offline regression tests. Live SMS requires credentials and explicit
approval; no delivery or sandbox verification is claimed. Exact executions and
CI results are recorded in the PR evidence for the tested commit.
