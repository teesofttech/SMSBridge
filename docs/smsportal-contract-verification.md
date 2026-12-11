---
title: SMSPortal contract verification
layout: default
---

Contract checked on 11 December 2026 against SMSPortal's official
[REST overview](https://docs.smsportal.com/docs/rest.md),
[authentication schema](https://docs.smsportal.com/reference/post_authentication.md),
[v3 send schema](https://docs.smsportal.com/reference/bulkmessages_postv3.md),
[quick start](https://docs.smsportal.com/docs/quickstart.md) and
[error codes](https://docs.smsportal.com/docs/rest-error-codes.md).

The quick-start recipe uses the older `/BulkMessages` endpoint and Basic
authentication directly. This adapter follows issue #45's v3 endpoint and
separate token acquisition instead. The authentication schema names the fields
`token`, `schema` and `expiresInMinutes`. The returned scheme is used after
validation as header text; it is not assumed to be Bearer. A new token is obtained
per send, avoiding a shared cache and expiry/concurrency behavior in this version.

The v3 schema nests send results beneath `sendResponse` and defines `eventId` as
an integer batch reference. One SDK send creates a batch containing exactly one
message, so that event reference identifies the submission. Integer tokens are
read without floating-point conversion. `messages` counts enqueued messages;
`parts` can be larger for a multipart SMS. The adapter checks the former and
does not treat the latter as a recipient count.

`errors` are send-wide errors and `errorReport.faults` are message faults. Either
prevents a successful result. Conflicting responses reporting both errors and an
enqueued message preserve uncertain acceptance. Unknown or incomplete success
responses also preserve uncertain acceptance. Only known error codes are exposed;
provider error text, sample content, destinations, credentials and tokens are not
returned in diagnostics.

Tests cover request payloads, Basic/token headers, returned auth schemes, optional
customer IDs, sender overrides, Unicode, authentication rejection and malformed
tokens, large event IDs, send-wide errors, faults, unexpected acknowledgements,
HTTP/transport failures, unsupported response charsets, cancellation, configuration binding, disabled redirects
and real factory header redaction. Authentication and submission are distinguished
when setting `MayHaveBeenAccepted`. No live provider credentials were used.
