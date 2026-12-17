---
title: Orange SMS Africa and Middle East contract verification
layout: default
---

Contract reviewed on 17 December 2026 against Orange Developer's SMS Africa and Middle East
[getting started](https://developer.orange.com/apis/sms/getting-started) guide,
[API reference](https://developer.orange.com/apis/sms/api-reference) (Swagger 2.0),
[FAQ](https://developer.orange.com/apis/sms/faq) and the
[2-legged OAuth v3 guide](https://developer.orange.com/tech_guide/2-legged-oauth-2-v3/),
for issue #103.

Tokens come from `POST https://api.orange.com/oauth/v3/token` with
`Authorization: Basic base64(client_id:client_secret)`, `Content-Type:
application/x-www-form-urlencoded`, `Accept: application/json` and
`grant_type=client_credentials`. The response holds `token_type: "Bearer"`, `access_token`
and `expires_in`, which the SMS page shows as the string `"3600"` and the OAuth guide as the
number `3600`; both are accepted. Tokens last an hour and are renewed ten seconds early. An
API call with an expired token returns 401 with `code: 42` ("Expired credentials"); the
adapter then discards the token and reports a transient failure without resending the SMS.
Token endpoint errors are reported before any SMS is sent. 408, 429, 5xx, transport errors
and unreadable token responses are transient and allow failover; 400, 401 and 403 mean the
credentials or client were rejected, so they are permanent and do not.

The send operation is `POST /smsmessaging/v1/outbound/{senderAddress}/requests` on
`https://api.orange.com`, with the sender address URL-encoded in the path
(`tel%3A%2B2250000`) and `Authorization: Bearer {token}`. The body is an
`outboundSMSMessageRequest` with `address` (the recipient as `tel:+` and the international
number), `senderAddress` (the same country number), an optional `senderName` and
`outboundSMSTextMessage.message`. The documented country numbers are `tel:+` followed by the
country code and `0000`: Botswana 267, Burkina Faso 226, Cameroon 237, Côte d'Ivoire 225,
Guinea 224, Guinea-Bissau 245, DR Congo 243, Jordan 962, Liberia 231, Mali 223,
Madagascar 261, Senegal 221 and Tunisia 216. One base URL serves every country. Sender names
have at most 11 letters, digits or spaces and must be approved; an unapproved name returns a
400 `requestError`. The Swagger also defines `clientCorrelator` and `receiptRequest`, which
the guide's examples do not use; the adapter does not send them.

An accepted request returns HTTP 201 with the request echoed and a `resourceURL` ending in
`/requests/{resource_id}`; that ID is used as the message ID and matches delivery receipts.
A 201 without a usable `resourceURL` is reported as possibly accepted.

Send errors use `{ requestError: { serviceException | policyException: { messageId, text,
variables } } }`: SVC0001 to SVC0004 and SVC0280 (400), POL0001, POL0003 and POL0007 (403),
SVC0005 (409) and SVC1000 (503). Common errors use `{ code, message, description }`: 20 to 28
(400), 40 to 42 (401), 50 to 53 (403), 60 (404), 63 (408), 69 (409), 53 (429), 1 (500),
5 and 6 (503) and others. The message ID or code is kept in `ErrorCode`; text, variables and
descriptions are not copied. Code 53 ("Too many requests", the 5 SMS per second limit) is a
refusal and transient. 409, any other 429, 408 and 5xx are reported as possibly accepted.
Redirects are not followed, and a 3xx is reported as possibly accepted.

The docs do not document the error for an exhausted SMS bundle, and do not say whether a
409 means an earlier request was accepted.

Tests cover token acquisition, reuse and renewal, string and numeric expiry, token
invalidation on 401, token failures, the URL and JSON body, sender name and recipient
validation, documented success and errors, rate limiting, HTTP failures, configuration and
fluent registration, redirect suppression, header redaction and failover behaviour. All
provider requests are mocked. No live account or paid SMS requests were used.
