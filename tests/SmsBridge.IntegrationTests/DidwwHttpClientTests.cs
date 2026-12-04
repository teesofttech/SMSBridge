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

public sealed class DidwwHttpClientTests
{
    private const string Endpoint = "https://sms-out.didww.com/outbound_messages";
    private const string Username = "didww-user-fixture";
    private const string Password = "didww-password-fixture";
    private const string Recipient = "+12025550123";
    private const string Body = "Private SMS fixture";

    [Theory]
    [InlineData(false, 201)]
    [InlineData(true, 201)]
    [InlineData(false, 401)]
    [InlineData(true, 401)]
    public async Task RegisteredClient_RedactsBasicAuthenticationFromTraceLogs(
        bool fromConfiguration, int status)
    {
        var encodedCredentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Username}:{Password}"));
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond(request =>
        {
            // Prove the credential reaches the transport while the real factory loggers remain installed.
            request.Headers.Authorization!.Scheme.Should().Be("Basic");
            request.Headers.Authorization.Parameter.Should().Be(encodedCredentials);
            return new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new StringContent(status == 201
                    ? """{"data":{"type":"outbound_messages","id":"message-fixture"}}"""
                    : $$"""{"errors":[{"title":"{{Username}} {{Password}} {{Recipient}} {{Body}}"}]}""",
                    Encoding.UTF8, "application/vnd.api+json")
            };
        });
        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        // .NET defaults can redact all headers. Start with permissive host logging so
        // removing the provider's explicit redaction would expose the fixture and fail.
        services.AddHttpClient(HttpClientNames.Didww).RedactLoggedHeaders(_ => false);
        RegisterDidww(services, fromConfiguration);
        services.AddHttpClient(HttpClientNames.Didww).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = Body });

        result.Success.Should().Be(status == 201);
        handler.VerifyNoOutstandingExpectation();
        var logs = string.Join('\n', capture.Entries);
        // Positive controls prevent a disabled logger or an unused named client from making this pass.
        logs.Should().Contain("System.Net.Http.HttpClient.SmsBridge.Didww");
        logs.Should().Contain("Authorization: *");
        logs.Should().NotContain(Username);
        logs.Should().NotContain(Password);
        logs.Should().NotContain($"{Username}:{Password}");
        logs.Should().NotContain(encodedCredentials);
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(Body);
        result.ErrorMessage.Should().NotContain(Username);
        result.ErrorMessage.Should().NotContain(Password);
    }

    private static SmsBridgeBuilder RegisterDidww(IServiceCollection services, bool fromConfiguration)
    {
        if (fromConfiguration)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SmsBridge:DefaultProvider"] = "didww",
                ["SmsBridge:Providers:didww:Type"] = "Didww",
                ["SmsBridge:Providers:didww:Username"] = Username,
                ["SmsBridge:Providers:didww:Password"] = Password,
                ["SmsBridge:Providers:didww:From"] = "+12025550100"
            }).Build();
            return services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        }

        return services.AddSmsBridge(options =>
        {
            options.DefaultProvider = "didww";
            options.Providers.Add("didww", new SmsProviderOptions { Type = SmsProviderType.Didww });
        }).UseDidww("didww", options =>
        {
            options.Username = Username;
            options.Password = Password;
            options.From = "+12025550100";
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
