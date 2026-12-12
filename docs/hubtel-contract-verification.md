---
title: Hubtel contract verification
layout: default
---

Contract reviewed on 12 December 2026 against Hubtel's official
[Quick Send GET reference](https://developers.hubtel.com/docs/api/v1/sms/send-sms-quick),
[SMS response codes](https://developers.hubtel.com/docs/api/v1/sms),
[older business SMS guide](https://developers.hubtel.com/docs/api-documentation/notification-apis/sms)
and [authentication guide](https://developers.hubtel.com/docs/get-started/keys).

Issue #47 requests URL authentication with `clientid` and `clientsecret`, plus
`from`, `to` and `content`. The current GET reference confirms this request and
provides a cURL example using query credentials. It also displays generic Basic
authentication metadata; the adapter follows the explicit query-auth contract,
without adding a Basic header. Hubtel recommends POST for new integrations;
POST and Basic authentication are outside this issue's requested implementation.

The old personal documentation links in the issue could not be retrieved. The
issue's default host, `devp-sms03726-api.hubtel.com`, is retained for compatibility
with its requested scope but has not been validated against a live account.
The current business reference lists `sms.hubtel.com`. `BaseUrl` is configurable;
users must confirm their account's assigned endpoint before sending.

The endpoint-specific reference and the business guide's “Simple SEND SMS GET”
section supply a top-level `rate`, `messageId`, numeric `status`, `networkId`,
`clientReference` and `statusDescription`. That sample is used in
HubtelResponseMapperTests. The business guide's `batchId`/`data` envelope belongs
to “Batch Simple Messaging”, which uses `POST /v1/messages/batch/simple/send`.
This adapter does not infer single-recipient success from unsupported envelopes;
such acknowledgements remain uncertain.

The response-code table documents SMS `0` on HTTP 200/201 as accepted for onward
delivery, and SMS `100`, `1` and `2` as rejections even on HTTP 201. Tests for
nonzero statuses use synthetic envelopes based on that table, not claimed live
failure samples. Unknown statuses are not assumed safe to retry. Even 429
retains uncertain acceptance because the reviewed contract does not guarantee
safe resubmission. IDs on failed acknowledgements are retained for reconciliation
when they have a bounded token shape. Raw provider descriptions are not exposed.

Tests cover request encoding, sender override, acknowledgement mapping,
HTTP and transport failures, cancellation, unreadable charsets, registration,
redirect suppression and factory logging privacy. No credentials or live provider
requests were used.
