---
layout: default
title: Kaleyra contract verification
---

# Kaleyra contract verification

Reviewed December 3, 2026 for issue #13. No real credentials or live SMS used.

Sources are current official portal documentation:

- [Send the First SMS](https://developers.kaleyra.io/docs/sms-api-send-the-first-sms):
  four account pods, JSON `POST /v1/{sid}/sms`, `api-key`, required sender,
  recipient, text and callback profile; region-specific route types.
- [SMS Error Codes](https://developers.kaleyra.io/docs/sms-error-codes): HTTP 200
  and 202 success, documented provider rejection codes, 4000-character limit.
- [Single SMS reference](https://developers.kaleyra.io/reference/api-reference-single-sms-api):
  navigation corroborates the currently documented SMS API family.

Exact retrieved Markdown snapshots (mutable portal URLs, not upstream Git revisions):

| Source | SHA-256 |
| --- | --- |
| Send guide | `05118ce1da639019d222d3f19e2fdc151cfa67952b786b1ec5b9a7729ce3722a` |
| Errors | `fe4be298ac94c12fdbd7bcbdc32e3d1a98d88ce281ca3b6cda483b700d52143e` |

The issue's `api.kaleyra.io/v1/{sid}/messages` plus `type: SMS` and `sender_id`
are superseded by the current first-SMS guide's pod-specific `/sms`, `sender`
and documented route types. The adapter restricts its host to the Singapore, Europe and NorthAmerica pods;
no user-controlled credential destination is accepted.

The success example contains batch `id`, `totalCount`, `data[].message_id`,
`data[].recipient` and empty `error`. The adapter requires one matching recipient,
a nonblank string per-recipient ID, batch ID, count one, no code and an empty
error object. It returns the individual ID and marks Accepted, not Delivered.
Known documented rejection codes use fixed safe descriptions, never raw messages.
HTTP 429 and malformed/contradictory success conservatively suppress failover.

The portal says text is required, but also says body takes precedence over and
ignores template_id while Indian customers require a registered template. That
regional template ambiguity cannot be resolved with mocked tests. India is therefore excluded from this initial adapter, alongside template-based
messages and template rendering. There is no supported India Region setting or
India endpoint. Verify the exact account/template requirements with Kaleyra
before adding that region. Callback profile configuration, KYC, sender approval and
actual delivery remain unverified for all regions. No publicly verified current
SDK OpenAPI was used or claimed; evidence comes from the official portal snapshots.
