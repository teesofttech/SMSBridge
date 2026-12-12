---
title: SignalWire contract verification
layout: default
---

Contract reviewed on 12 December 2026 against SignalWire's
[Compatibility API overview](https://signalwire.com/docs/compatibility-api),
[Create a Message](https://signalwire.com/docs/compatibility-api/rest/messages/create-message),
[error codes](https://signalwire.com/docs/compatibility-api/rest/error-codes),
[status callback](https://signalwire.com/docs/compatibility-api/rest/messages/webhooks/sms-status-callback),
[authorization](https://signalwire.com/docs/apis/authorization) and
[rate limit](https://signalwire.com/docs/platform/rate-limits) pages, for issue #53.

The create operation is
`POST https://YOUR_SPACE.signalwire.com/api/laml/2010-04-01/Accounts/{AccountSid}/Messages`
with `Content-Type: application/x-www-form-urlencoded`. The documented path has no `.json`
suffix (issue #53 proposed `Messages.json`); `.json` appears only in returned resource URIs.
`{AccountSid}` is the Project ID. Authentication is HTTP Basic with the Project ID as
username and an API token, which needs the Messaging scope, as password. The Space is the
subdomain of the dashboard URL and HTTPS is required.

Parameters sent: `To` and `From` (E.164; From must be a purchased number, error 21210),
`Body`, and `StatusCallback` when configured. `MessagingServiceSid`, `MediaUrl`, `SendAsMms`,
`ApplicationSid`, `MaxPrice` and `ValidityPeriod` are not exposed. SignalWire also documents
a JSON REST API (`/api/messaging/messages`); the Compatibility API is used because issue #53
targets it and it returns the message `sid`.

A created message returns HTTP 201 with the message resource. The documented example
populates `error_code` and `error_message` alongside `status: "queued"`, so status, not the
error fields, decides the outcome. The create enum is queued, initiated, sent, failed,
delivered, undelivered and received; the callback enum adds sending and receiving.
Outbound in-flight statuses are acceptance; failed and undelivered are permanent failures;
inbound statuses are unexpected and uncertain. A created resource with an undocumented or
missing status (for example the Twilio-style `accepted` or `scheduled`) is treated as
acceptance because the `sid` confirms creation.

Errors: 400 and 422 return `code`, `message`, `more_info` and `status` (code as an integer
or numeric string); no example bodies are published, so the tests use synthetic bodies.
401 is usually the plain text `Unauthorized`. 404 and 429 are not documented for create;
throughput above the rate limit is queued rather than rejected, and error code 20429 is
documented as "too many requests". Idempotency is not documented, so HTTP 408/429/5xx,
timeouts and transport errors other than DNS failure suppress failover.

Redirects are not followed, but a 3xx does not prove the request was unprocessed, so it is
reported as possibly accepted and suppresses failover.

Status callbacks are form-encoded POSTs with `MessageStatus`, `MessageSid`, `ErrorCode`
and related fields; webhook handling is an application responsibility.

Tests cover the form body, Basic authentication, the documented resource, statuses, error
codes, HTTP and transport failures, cancellation, configuration and fluent registration,
redirect suppression, header redaction and failover behaviour.
All provider requests are mocked. No live account or paid SMS requests were used.
