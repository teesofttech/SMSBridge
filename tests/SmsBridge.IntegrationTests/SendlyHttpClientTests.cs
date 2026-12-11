using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.IntegrationTests;

public sealed class SendlyHttpClientTests
{
    private const string Endpoint = "https://sendly.ng/api/v1/messages/send";
    private const string ApiKey = "pk_fixture.sendly-secret-fixture";
    private const string SenderId = "SMSBridge";
    private const string Recipient = "+2348012345678";
    private const string Body = "Private SMS fixture";

    [Theory]
    [InlineData(false, 200)]
    [InlineData(true, 200)]
    [InlineData(false, 401)]
    [InlineData(true, 401)]
    public async Task RegisteredClient_KeepsTheApiKeyAndMessageOutOfTraceLogs(
        bool fromConfiguration, int status)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            // Prove the credential reaches the transport while the real factory loggers remain installed.
            request.Headers.Authorization!.ToString().Should().Be($"Bearer {ApiKey}");
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            json.RootElement.GetProperty("recipient").GetString().Should().Be(Recipient);
            request.RequestUri!.Query.Should().BeEmpty();
            return new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new StringContent(status == 200
                    ? """{"data":{"messageId":"424242","status":"SUBMITTED"}}"""
                    : $$$"""{"error":{"code":"SEND_FAILED","message":"{{{ApiKey}}} {{{Recipient}}} {{{Body}}}"}}""",
                    Encoding.UTF8, "application/json")
            };
        });
        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        // .NET defaults can redact all headers. Start with permissive host logging so
        // removing the provider's explicit redaction would expose the fixture and fail.
        services.AddHttpClient(HttpClientNames.Sendly).RedactLoggedHeaders(_ => false);
        RegisterSendly(services, fromConfiguration);
        services.AddHttpClient(HttpClientNames.Sendly).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = Body });

        result.Success.Should().Be(status == 200);
        if (status == 200) result.ProviderMessageId.Should().Be("424242");
        handler.VerifyNoOutstandingExpectation();
        var logs = string.Join('\n', capture.Entries);
        // Positive controls prevent a disabled logger or an unused named client from making this pass.
        logs.Should().Contain("System.Net.Http.HttpClient.SmsBridge.Sendly");
        logs.Should().NotContain(ApiKey);
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(Body);
        result.ErrorMessage.Should().NotContain(ApiKey);
        result.ErrorMessage.Should().NotContain(Recipient);
        result.ErrorMessage.Should().NotContain(Body);
    }

    private static SmsBridgeBuilder RegisterSendly(IServiceCollection services, bool fromConfiguration)
    {
        if (fromConfiguration)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SmsBridge:DefaultProvider"] = "sendly",
                ["SmsBridge:Providers:sendly:Type"] = "Sendly",
                ["SmsBridge:Providers:sendly:ApiKey"] = ApiKey,
                ["SmsBridge:Providers:sendly:SenderId"] = SenderId
            }).Build();
            return services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        }

        return services.AddSmsBridge(options =>
        {
            options.DefaultProvider = "sendly";
            options.Providers.Add("sendly", new SmsProviderOptions { Type = SmsProviderType.Sendly });
        }).UseSendly("sendly", options =>
        {
            options.ApiKey = ApiKey;
            options.SenderId = SenderId;
        });
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Entries { get; } = new();
        public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, Entries);
        public void Dispose() { }

        private sealed class CapturingLogger(string category, ConcurrentQueue<string> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) => entries.Enqueue(category + ": " + formatter(state, exception));
        }
    }
}
