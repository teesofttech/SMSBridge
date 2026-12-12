---
title: FireText contract verification
layout: default
---

Contract reviewed on 12 December 2026 against the official
[API documentation](https://www.firetext.co.uk/docs) and the
[FireText PHP SDK](https://github.com/FireText/FireText-PHP-SDK) send examples, for issue #52.

`https://www.firetext.co.uk/api/sendsms` accepts parameters "via HTTP POST or GET". The
adapter uses a form-encoded POST so the API key and message never appear in the request
line. Authentication uses `apiKey`, documented as the preferred alternative to
username/password. Parameters sent: `to` ("Remove the '+' sign and any leading zeros when
using international codes"), `from` ("alpha numeric ... Min 3 chars, max 11 chars"),
`message` ("up to 612 characters") and `unicode=2` (auto-detect; `0`, the default, is GSM
only). `schedule`, `reference`, `group`, `receipt`, `template` and `subaccount` are not
exposed. `to` accepts up to 50 comma-separated numbers; the adapter sends exactly one.

Issue #52 proposed `/api/sendsms/json`. The documentation describes `/json` generally but
gives no JSON response for sendsms. The documented response is the plain-text string
`<status no>:<no of credits used> <description>`, for example `0:1 SMS successfully queued`,
and "On success, the HTTP response headers will include X-Message", a message identifier.
The adapter therefore uses the documented endpoint and plain-text reply. Status `0` is
acceptance; a malformed `X-Message` value is treated as contradictory and uncertain.

Documented status codes: 0 queued, 1 authentication, 2 destination number(s), 3 from,
4 group, 5 message, 6 send time, 7 insufficient credit, 8 receipt URL, 9 sub-account,
10 and 11 repeat settings, 12 message loop detected. Statuses 1–12 are request refusals.
On an HTTP 2xx reply without an `X-Message` header they are mapped as permanent failures
with the status as `ErrorCode`. On a non-2xx reply the HTTP status is used instead (for
example HTTP 400 with `1:0` gives `ErrorCode` `400`), and a refusal status that arrives
with an `X-Message` header is contradictory, so it is reported as uncertain with no
`ErrorCode`. HTTP statuses for errors, rate
limits and duplicate protection are not documented, so HTTP 408/429/5xx, timeouts and
transport errors other than DNS failure suppress failover. Redirects are not followed, but a
3xx does not prove the POST was unprocessed, so it is also reported as possibly accepted.

Delivery receipts POST `mobile`, `status` (0 delivered, 1 declined, 2 undelivered),
`reference` and `time` to the account's receipt URL; receipt handling is an application
responsibility.

Tests cover the form body, sender override, local validation, the documented reply and
statuses, the identifier header, unrecognised replies, HTTP and transport failures,
cancellation, charset handling, configuration and fluent registration, redirect
suppression, log contents and failover behaviour.
All provider requests are mocked. No live account or paid SMS requests were used.
