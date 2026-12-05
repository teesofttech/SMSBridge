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

public sealed class SemaphoreHttpClientTests
{
    private const string Endpoint = "https://api.semaphore.co/api/v4/messages";
    private const string ApiKey = "semaphore-api-key-fixture";
    private const string SenderName = "SMSBridgeFixture";
    private const string Recipient = "+639171234567";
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
            var form = await request.Content!.ReadAsStringAsync();
            form.Should().Contain($"apikey={ApiKey}");
            request.RequestUri!.Query.Should().BeEmpty();
            return new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new StringContent(status == 200
                    ? """[{"message_id":424242,"status":"Pending"}]"""
                    : $$"""{"message":["{{ApiKey}} {{Recipient}} {{Body}}"]}""",
                    Encoding.UTF8, "application/json")
            };
        });
        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        // .NET defaults can redact all headers. Start with permissive host logging so
        // removing the provider's explicit redaction would expose the fixture and fail.
        services.AddHttpClient(HttpClientNames.Semaphore).RedactLoggedHeaders(_ => false);
        RegisterSemaphore(services, fromConfiguration);
        services.AddHttpClient(HttpClientNames.Semaphore).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = Body });

        result.Success.Should().Be(status == 200);
        if (status == 200) result.ProviderMessageId.Should().Be("424242");
        handler.VerifyNoOutstandingExpectation();
        var logs = string.Join('\n', capture.Entries);
        // Positive controls prevent a disabled logger or an unused named client from making this pass.
        logs.Should().Contain("System.Net.Http.HttpClient.SmsBridge.Semaphore");
        logs.Should().NotContain(ApiKey);
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(Body);
        result.ErrorMessage.Should().NotContain(ApiKey);
        result.ErrorMessage.Should().NotContain(Recipient);
        result.ErrorMessage.Should().NotContain(Body);
    }

    private static SmsBridgeBuilder RegisterSemaphore(IServiceCollection services, bool fromConfiguration)
    {
        if (fromConfiguration)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SmsBridge:DefaultProvider"] = "semaphore",
                ["SmsBridge:Providers:semaphore:Type"] = "Semaphore",
                ["SmsBridge:Providers:semaphore:ApiKey"] = ApiKey,
                ["SmsBridge:Providers:semaphore:SenderName"] = SenderName
            }).Build();
            return services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        }

        return services.AddSmsBridge(options =>
        {
            options.DefaultProvider = "semaphore";
            options.Providers.Add("semaphore", new SmsProviderOptions { Type = SmsProviderType.Semaphore });
        }).UseSemaphore("semaphore", options =>
        {
            options.ApiKey = ApiKey;
            options.SenderName = SenderName;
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
