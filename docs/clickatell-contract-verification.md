---
title: Clickatell contract verification
layout: default
---

Contract reviewed on 16 December 2026 against the Clickatell
[One API reference](https://help.clickatell.com/developers-api-reference/reference/one-api)
and [status codes and errors](https://help.clickatell.com/developers-documentation/channels/whatsapp-and-sms-one-api/status-codes-and-errors),
for issue #59. `docs.clickatell.com` now redirects to `help.clickatell.com`. The legacy
Developers' Central HTTP/REST API on `api.clickatell.com` is archived and was not used.

The operation is `POST https://platform.clickatell.com/v1/message` with a JSON body. The
security scheme is an API key in the `Authorization` header; no `Bearer` prefix is
documented, so the integration key is sent as the raw header value.

The body is `{ "messages": [ ... ] }` (1 to 100 items). Each SMS item needs `to`, an MSISDN
"in international format, no leading +", plus `channel: "sms"` and `content` (UTF-8). `from`
is the two-way number, required for two-way messaging in the USA. The `from` format is not
documented; a `+`-prefixed number is sent without the `+` to match the `to` MSISDN format,
and sender IDs are sent as given. The adapter sends exactly one item and omits `from` when
none is configured. No SMS character limit is documented;
errors `24` and `100` report oversized content.

HTTP 202 means success; the response is `{ messages: [{ apiMessageId, accepted, to,
clientMessageId, error }], error }`. A send is treated as accepted only with one item,
`accepted: true`, a well-formed `apiMessageId` and no error. 207 (mixed results) cannot
occur for a single message; it would fall through to the uncertain path.

Errors carry `{ code, description }`, either globally or per message. Documented global
errors include `1` invalid key (401), `2`/`3` inactive account or integration, `7` IP not
approved (401), `21` malformed payload and `43` rate limit. Message-level errors include `20`
insufficient balance (402), `23` invalid parameter, `25` invalid recipient, `26` opted out,
`44`/`45` FROM number problems and `110`/`111` US two-way requirements. The numeric code is
kept in `ErrorCode`; descriptions can echo the recipient, so they are not copied.

`43` is a refusal, so it is transient and allows failover. `18` (500) and `19` (503, "please
retry") are internal errors that do not prove the message was dropped, so they, like other
5xx, 408 and the undocumented 429, are reported as possibly accepted. Other 4xx are
permanent. Redirects are not followed, but a 3xx does not prove the request was
unprocessed, so it is reported as possibly accepted.

Status values (QUEUED, SENT_TO_SUPPLIER, DELIVERY_FAILURE, …) come from the status query or
callbacks, not the send response; status tracking is an application responsibility.

Tests cover the JSON body, raw-key authentication, optional `from`, documented success,
global and message-level errors, rate limiting, HTTP and transport failures, cancellation,
configuration and fluent registration, redirect suppression, header redaction and failover
behaviour. All provider requests are mocked. No live account or paid SMS requests were used.
