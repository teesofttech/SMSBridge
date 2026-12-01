---
title: SMSBridge Documentation
layout: default
---

<section class="intro-panel">
  <p>
    SMSBridge helps .NET applications send SMS through multiple providers,
    switch providers without rewriting application code, and parse delivery
    webhooks. .NET 10 is the minimum, and .NET 11 is supported.
  </p>
</section>

<section class="doc-grid" aria-label="Documentation sections">
  <a class="doc-card" href="{{ '/getting-started.html' | relative_url }}">
    <strong>Getting Started</strong>
    <p>Install SMSBridge, register a provider, and send your first SMS.</p>
  </a>
  <a class="doc-card" href="{{ '/providers.html' | relative_url }}">
    <strong>Providers</strong>
    <p>Find settings, setup examples and official API references for every supported gateway.</p>
  </a>
  <a class="doc-card" href="{{ '/switching-providers.html' | relative_url }}">
    <strong>Switching Providers</strong>
    <p>Change providers without coupling your application to vendor code.</p>
  </a>
  <a class="doc-card" href="{{ '/failover.html' | relative_url }}">
    <strong>Failover</strong>
    <p>Understand when SMSBridge can safely retry through a fallback provider.</p>
  </a>
  <a class="doc-card" href="{{ '/webhooks.html' | relative_url }}">
    <strong>Webhooks</strong>
    <p>Parse delivery status callbacks from supported SMS providers.</p>
  </a>
  <a class="doc-card" href="{{ '/troubleshooting.html' | relative_url }}">
    <strong>Results and troubleshooting</strong>
    <p>Read send results, diagnose failures and collect traces.</p>
  </a>
  <a class="doc-card" href="{{ '/api-reference.html' | relative_url }}">
    <strong>API reference</strong>
    <p>Look up the SDK's public types, settings and extension points.</p>
  </a>
  <a class="doc-card" href="{{ '/playground.html' | relative_url }}">
    <strong>SMS gateway playground</strong>
    <p>Try simulated sends, compare gateway responses and copy a C# example.</p>
  </a>
</section>
