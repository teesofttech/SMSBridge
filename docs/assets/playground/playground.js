const form = document.querySelector('#send-form');
const gateway = form.elements.gateway;
const recipient = form.elements.recipient;
const message = form.elements.message;
const scenario = form.elements.scenario;
const sandboxControls = document.querySelector('#sandbox-controls');
const scenarioControls = document.querySelector('#scenario-controls');
const modeNote = document.querySelector('#mode-note');
const sendButton = document.querySelector('#send-button');
const summary = document.querySelector('#result-summary');
const resultFields = document.querySelector('#result-fields');
const copyButton = document.querySelector('#copy-example');
const copyStatus = document.querySelector('#copy-status');
const example = document.querySelector('#example');
const names = { 'esms-africa': 'eSMS Africa', voicebip: 'Voicebip' };

let sending = false;

function updateSendButton() {
  sendButton.disabled = sending || (!inSandbox() && !fixtures);
}

async function loadJson(url, options) {
  const response = await fetch(url, options);
  if (!response.ok) {
    throw new Error('The request failed.');
  }
  return response.json();
}

function inSandbox() {
  return form.elements.mode.value === 'sandbox';
}

function updateMode() {
  const sandbox = inSandbox();
  for (const option of gateway.options) {
    option.disabled = sandbox && !sandboxGateways.includes(option.value);
  }
  if (gateway.selectedOptions[0]?.disabled) {
    gateway.value = sandboxGateways[0];
  }
  scenarioControls.hidden = sandbox;
  scenario.disabled = sandbox;
  sendButton.textContent = sandbox ? 'Send to provider sandbox' : 'Simulate send';
  modeNote.textContent = sandbox
    ? 'The test recipient and message are sent to the selected provider’s sandbox.'
    : 'Simulated mode uses sample responses. No SMS is sent.';
  resultFields.hidden = true;
  summary.textContent = sandbox
    ? 'Run a sandbox send to see the mapped response.'
    : fixtures
      ? 'Run a simulated send to see the mapped response.'
      : 'Could not load the sample responses. Reload the page to try again.';
  updateSendButton();
  updateExample();
}

function csharpString(value) {
  return JSON.stringify(value).replace(/[\u0085\u2028\u2029]/g, character =>
    '\\u' + character.codePointAt(0).toString(16).padStart(4, '0')
  );
}

function updateExample() {
  const voicebip = gateway.value === 'voicebip';
  const type = voicebip ? 'Voicebip' : 'EsmsAfrica';
  const prefix = voicebip ? 'pk_test_' : 'esms_test_';
  const settings = voicebip
    ? [
        '    options.AgentId = Environment.GetEnvironmentVariable("PLAYGROUND_AGENT_ID");',
        '    options.From = Environment.GetEnvironmentVariable("PLAYGROUND_FROM");',
      ]
    : ['    options.From = Environment.GetEnvironmentVariable("PLAYGROUND_FROM");'];
  example.textContent = [
    'using System.Text.Json;',
    'using System.Text.Json.Serialization;',
    'using Microsoft.Extensions.DependencyInjection;',
    'using SmsBridge.Abstractions;',
    'using SmsBridge.DependencyInjection;',
    'using SmsBridge.Options;',
    '',
    'var key = Environment.GetEnvironmentVariable("PLAYGROUND_API_KEY");',
    'if (key is null || !key.StartsWith("' + prefix + '", StringComparison.Ordinal))',
    '    throw new InvalidOperationException("Set PLAYGROUND_API_KEY to a sandbox key.");',
    '',
    'var services = new ServiceCollection().AddLogging();',
    'services.AddSmsBridge(options =>',
    '{',
    '    options.DefaultProvider = "sandbox";',
    '    options.Providers["sandbox"] = new SmsProviderOptions { Type = SmsProviderType.' + type + ' };',
    '}).Use' + type + '("sandbox", options =>',
    '{',
    '    options.ApiKey = key;',
    ...settings,
    '});',
    '',
    'using var serviceProvider = services.BuildServiceProvider();',
    'var client = serviceProvider.GetRequiredService<ISmsClient>();',
    'var result = await client.SendAsync(new SmsMessage',
    '{',
    '    To = ' + csharpString(recipient.value) + ',',
    '    Body = ' + csharpString(message.value),
    '});',
    '',
    'var json = new JsonSerializerOptions',
    '{',
    '    Converters = { new JsonStringEnumConverter<SmsDeliveryStatus>() }',
    '};',
    'Console.WriteLine(JsonSerializer.Serialize(result, json));',
  ].join('\n');
  copyStatus.textContent = '';
}

function showResult(name, result, sandbox) {
  const mode = sandbox ? 'Provider sandbox' : 'Simulated';
  let meaning = 'The gateway rejected the submission.';
  if (result.mayHaveBeenAccepted) {
    meaning = 'Acceptance is uncertain. Check provider records before sending again.';
  } else if (result.success) {
    meaning = result.status === 'Delivered'
      ? 'The sandbox reported delivery. No live SMS was delivered.'
      : 'The gateway acknowledged the submission. Delivery has not been confirmed.';
  }
  document.querySelector('#result-gateway').textContent = names[name];
  document.querySelector('#result-status').textContent = result.status === 'Failed' && result.mayHaveBeenAccepted
    ? 'Failed (acceptance uncertain)'
    : result.status;
  document.querySelector('#result-id').textContent = result.providerMessageId ?? 'Unavailable';
  document.querySelector('#result-error').textContent = result.errorCode ?? 'None';
  resultFields.hidden = false;
  summary.textContent = mode + ' · ' + meaning;
}

const [fixtures, sandboxGateways] = await Promise.all([
  loadJson(new URL('./scenarios.json', import.meta.url)).catch(() => null),
  document.querySelector('meta[name="smsbridge-sandbox"]')
    ? loadJson('api/sandbox').catch(() => [])
    : [],
]);
sandboxControls.hidden = sandboxGateways.length === 0;

form.addEventListener('input', () => {
  if (message.value.trim()) {
    message.setCustomValidity('');
  }
  updateExample();
});
form.addEventListener('change', event => {
  if (event.target.name === 'mode') {
    updateMode();
  }
});
form.addEventListener('submit', async event => {
  event.preventDefault();
  if (sending || (!inSandbox() && !fixtures)) {
    return;
  }
  if (message.value.trim() === '') {
    message.setCustomValidity('Enter a message.');
    message.reportValidity();
    return;
  }

  const name = gateway.value;
  const sandbox = inSandbox();
  resultFields.hidden = true;
  sending = true;
  sandboxControls.disabled = true;
  updateSendButton();
  summary.textContent = sandbox ? 'Waiting for the provider sandbox…' : 'Loading simulated response…';
  try {
    const result = sandbox ? await loadJson('api/sandbox/send', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ gateway: name, recipient: recipient.value, message: message.value }),
    }) : fixtures[name][scenario.value].result;
    showResult(name, result, sandbox);
  } catch {
    summary.textContent = sandbox
      ? 'No result was received. Check the sandbox configuration and provider records before sending again.'
      : 'The sample response could not be displayed. Reload the page to try again.';
  } finally {
    sending = false;
    sandboxControls.disabled = false;
    updateSendButton();
  }
});

copyButton.addEventListener('click', async () => {
  try {
    await navigator.clipboard.writeText(example.textContent);
    copyStatus.textContent = 'C# example copied.';
  } catch {
    const range = document.createRange();
    range.selectNodeContents(example);
    const selection = window.getSelection();
    selection.removeAllRanges();
    selection.addRange(range);
    copyStatus.textContent = 'Example selected. Use your browser’s copy shortcut.';
  }
});

updateMode();
copyButton.disabled = false;
