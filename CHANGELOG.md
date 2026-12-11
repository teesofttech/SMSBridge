# Changelog

All notable changes to SMSBridge will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

---

## [Unreleased]

### Added

- Sendly (Nigeria) outbound SMS provider with Bearer API key authentication, per-send or caller-supplied `Idempotency-Key`, sender ID and route mapping, safe failure classification and fluent/configuration registration (#172).

- Telerivet REST API outbound SMS provider with project and optional route configuration, Message Review (`pending_review`) handling, safe failure classification and fluent/configuration registration (#195).

- SMSPortal REST v3 outbound SMS provider with per-send token authentication, sender overrides, optional customer correlation, safe failure classification and fluent/configuration registration (#45).

- Gupshup Enterprise SMS outbound provider with form-body credentials, sender ID (mask), automatic Unicode message type, recipient-list rejection and fluent/configuration registration (#22).

- Semaphore outbound SMS provider with optional approved sender name, recipient-list rejection and fluent/configuration registration (#169).

- DIDWW outbound SMS provider with fluent and configuration-based registration (#150).

- Route Mobile SGN JSON outbound SMS with single-recipient result validation, Unicode encoding and fluent/configuration registration (#14).

- MSG91 template SMS adapter with explicit body-variable mapping, authkey header and fluent/configuration registration (#21).

- Kaleyra regional v1 outbound SMS with explicit pod/type/callback configuration, per-recipient acceptance, API-key redaction and fluent/configuration registration (#13).

- D7 Networks outbound SMS with bearer authentication, automatic content encoding and fluent/configuration registration (#20).

- Taqnyat immediate outbound SMS with bearer authentication, international recipient normalization and strict submission result validation (#18).

- CM.com Business Messaging SMS with current header authentication, SMS-only channel routing, per-message acceptance checks and fluent/configuration registration (#12).

- ClickSend REST v3 outbound SMS with per-message acceptance checks, Basic credential redaction, conservative ambiguous-send handling and fluent/configuration registration (#11).

- BulkSMS.com JSON outbound SMS with API tokens, Unicode preservation, single-recipient acceptance validation and fluent/configuration registration (#16).

- CEQUENS SMS API provider with bearer authentication, strict single-recipient acceptance and fluent/configuration registration (#19).

- Bandwidth Messaging V2 outbound SMS with OAuth client credentials, single-recipient E.164 validation and fluent/configuration registration (#10). Tokens are cached per provider and renewed before expiry. Replace the unreleased Username/Password configuration with ClientId/ClientSecret; see the [pinned contract comparison](docs/bandwidth-contract-verification.md). Registered-client tests cover token acquisition, credential redaction, disabled redirects and conservative HTTP 429 failover suppression.

- mNotify BMS v2 quick SMS with single-recipient result validation and fluent/configuration registration (#58).

- Wigal FROG V3 general SMS provider for Ghana with submitted message references and fluent/configuration registration (#176).

- Textbelt outbound SMS with JSON POST, optional business identification and fluent/configuration registration (#153).

- Beem outbound SMS with configuration and fluent registration (#56).

- Sendexa, eSMS Africa, Celcom Africa, NextSMS v2 and WinSMS outbound SMS providers (#101, #115, #106, #112, #123).

- KudiSMS corporate outbound SMS provider with fluent and configuration-based registration (#92).

- Voicebip outbound SMS provider with fluent and configuration-based registration (#174).

- Mesaj outbound SMS provider with per-recipient result mapping (#93).

- Jusibe outbound SMS provider with fluent and configuration-based registration (#175).

- XCall outbound SMS provider with fluent and configuration-based registration (#100).

- Exotel outbound SMS provider with Singapore and Mumbai regions and optional DLT fields (#23).

- LINK Mobility Common Platform outbound SMS provider with fluent and configuration-based registration (#24).

- Esendex Message Dispatcher outbound SMS provider with fluent and configuration-based registration (#25).

- Textmagic REST API V2 outbound SMS provider with fluent and configuration-based registration (#26).

- seven.io outbound SMS provider with fluent and configuration-based registration (#27).

- Arkesel SMS V2 outbound provider with header-based authentication and per-recipient result mapping (#57).

- .NET 11 support for the SDK, samples, CI and release publishing. The full test suite runs on .NET 10 and .NET 11.
- NuGet package icon (#64)
- Documentation site logo and favicon (#65)

### Changed

- Polished the GitHub Pages documentation design (#66)

### Removed

- **Breaking:** The NuGet package now requires .NET 10 or later. Applications
  targeting .NET 8 or 9 should stay on the latest compatible SMSBridge release
  until they can upgrade their target framework.

## [0.5.0] - 2026-07-08

### Added

- AWS SNS SMS provider, including deterministic SigV4 signing coverage
- Unifonic SMS provider aligned with the current send-message API documentation
- Africa's Talking SMS provider using the documented legacy SMS endpoint
- GitHub Pages documentation landing page and Jekyll front matter for docs pages

## [0.4.0] - 2026-07-03

### Added

- SmartSMSSolutions SMS provider using the API-x endpoint, with response mapping,
  dependency injection registration, and tests
- Termii SMS provider using the Messaging API, with response mapping, dependency
  injection registration, and tests
- .NET 10 support for the SDK package, samples, tests, CI, and release publishing while preserving .NET 8 and .NET 9 targets.

### Changed

- Updated sample OpenAPI dependencies to avoid the vulnerable `Microsoft.OpenApi` transitive version
- Updated provider documentation and README support tables

## [0.3.0] - 2026-06-23

### Added

- MessageBird SMS provider with documented `AccessKey` authentication, request mapping,
  response/error normalization, dependency injection registration, and sample configuration
- Infobip SMS provider using the current SMS API v3, `App` authentication, response/error
  normalization, dependency injection registration, and sample configuration
- Delivery report parsing for Plivo, Sinch, and Telnyx
- Normalized delivery error codes and transient-failure metadata for provider webhooks
- Optional delivery callback configuration for Twilio, Plivo, and Sinch
- Configurable regional Sinch SMS API base URL

### Changed

- Aligned provider request, response, and retry behavior with current official documentation
- Added automatic Unicode selection for Vonage messages outside GSM-7
- Made automatic failover conservative for ambiguous network and provider `5xx` outcomes
- Updated provider, webhook, failover, and README documentation

## [0.2.0] - 2026-06-14

### Added

- Sinch SMS provider (`UseSinch()`) using the XMS Batches REST API with Bearer token authentication
- Plivo SMS provider (`UsePlivo()`) using the REST Message API with Basic authentication
- Telnyx SMS provider (`UseTelnyx()`) using the v2 Messages API with Bearer token authentication

## [0.1.0] - 2026-06-14

### Added

- Initial SDK foundation
- `ISmsClient` — the single interface application code depends on
- `SmsMessage`, `SmsSendResult`, `SmsDeliveryStatus`, `SmsProviderType`
- Twilio provider (outbound SMS via REST API)
- Vonage provider (outbound SMS via REST API)
- Configuration-based provider selection
- Per-message provider override
- Failover support (transient failure triggers automatic retry via backup provider)
- ASP.NET Core dependency injection support via `AddSmsBridge()` and fluent builder
- Basic logging via `ILogger<T>`
- OpenTelemetry-friendly activity tracing around send operations
- Webhook event normalisation for Twilio and Vonage
- Unit tests, provider tests, webhook tests, integration tests
- Sample projects: BasicSample, SwitchProviderSample, FailoverSample
- GitHub Actions CI workflow
