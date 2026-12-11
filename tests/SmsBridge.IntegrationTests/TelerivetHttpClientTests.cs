using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.IntegrationTests;

public sealed class TelerivetHttpClientTests
{
    private const string Endpoint = "https://api.telerivet.com/v1/projects/PJfixture123/messages/send";
    private const string ApiKey = "telerivet-api-key-fixture";
    private const string ProjectId = "PJfixture123";
    private const string RouteId = "RTfixture456";
    private const string Recipient = "+16505550123";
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
            request.Headers.Authorization!.Parameter.Should()
                .Be(Convert.ToBase64String(Encoding.UTF8.GetBytes(ApiKey + ":")));
            (await request.Content!.ReadAsStringAsync()).Should().Contain(RouteId);
            request.RequestUri!.Query.Should().BeEmpty();
            return new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new StringContent(status == 200
                    ? """{"id":"SM424242","status":"queued"}"""
                    : $$$"""{"error":{"code":"unauthorized","message":"{{{ApiKey}}} {{{Recipient}}} {{{Body}}}"}}""",
                    Encoding.UTF8, "application/json")
            };
        });
        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        // .NET defaults can redact all headers. Start with permissive host logging so
        // removing the provider's explicit redaction would expose the fixture and fail.
        services.AddHttpClient(HttpClientNames.Telerivet).RedactLoggedHeaders(_ => false);
        RegisterTelerivet(services, fromConfiguration);
        services.AddHttpClient(HttpClientNames.Telerivet).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = Body });

        result.Success.Should().Be(status == 200);
        if (status == 200) result.ProviderMessageId.Should().Be("SM424242");
        handler.VerifyNoOutstandingExpectation();
        var logs = string.Join('\n', capture.Entries);
        // Positive controls prevent a disabled logger or an unused named client from making this pass.
        logs.Should().Contain("System.Net.Http.HttpClient.SmsBridge.Telerivet");
        logs.Should().NotContain(ApiKey);
        logs.Should().NotContain(Convert.ToBase64String(Encoding.UTF8.GetBytes(ApiKey + ":")));
        logs.Should().Contain("Authorization: *");
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(Body);
        result.ErrorMessage.Should().NotContain(ApiKey);
        result.ErrorMessage.Should().NotContain(Recipient);
        result.ErrorMessage.Should().NotContain(Body);
    }

    private static SmsBridgeBuilder RegisterTelerivet(IServiceCollection services, bool fromConfiguration)
    {
        if (fromConfiguration)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SmsBridge:DefaultProvider"] = "telerivet",
                ["SmsBridge:Providers:telerivet:Type"] = "Telerivet",
                ["SmsBridge:Providers:telerivet:ApiKey"] = ApiKey,
                ["SmsBridge:Providers:telerivet:ProjectId"] = ProjectId,
                ["SmsBridge:Providers:telerivet:RouteId"] = RouteId
            }).Build();
            return services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        }

        return services.AddSmsBridge(options =>
        {
            options.DefaultProvider = "telerivet";
            options.Providers.Add("telerivet", new SmsProviderOptions { Type = SmsProviderType.Telerivet });
        }).UseTelerivet("telerivet", options =>
        {
            options.ApiKey = ApiKey;
            options.ProjectId = ProjectId;
            options.RouteId = RouteId;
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
