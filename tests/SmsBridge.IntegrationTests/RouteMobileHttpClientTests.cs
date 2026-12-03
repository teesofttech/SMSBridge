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

public sealed class RouteMobileHttpClientTests
{
    private const string Endpoint = "https://api.rmlconnect.net/bulksms/jsonbulksms";
    private const string Username = "routemobile-user-fixture";
    private const string Password = "routemobile-password-fixture";
    private const string Recipient = "+15552223333";
    private const string Body = "Private SMS fixture";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RegisteredHandler_DisablesAutomaticRedirects(bool fromConfiguration)
    {
        var services = new ServiceCollection().AddLogging();
        RegisterRouteMobile(services, fromConfiguration);
        using var provider = services.BuildServiceProvider();
        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>()
            .CreateHandler(HttpClientNames.RouteMobile);
        while (handler is DelegatingHandler delegating)
            handler = delegating.InnerHandler!;

        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Theory]
    [InlineData(false, 200)]
    [InlineData(true, 200)]
    [InlineData(false, 429)]
    [InlineData(true, 429)]
    public async Task RegisteredClient_SuppressesBodyCredentialsAndRedactsHeaders(
        bool fromConfiguration, int status)
    {
        var encodedCredentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Username}:{Password}"));
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            // Prove the credential reaches the transport while the real factory loggers remain installed.
            request.Headers.Authorization.Should().BeNull();
            var payload = System.Text.Json.JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            payload.RootElement.GetProperty("request")[0].GetProperty("username").GetString().Should().Be(Username);
            payload.RootElement.GetProperty("request")[0].GetProperty("password").GetString().Should().Be(Password);
            return new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new StringContent(status == 200 ? """{"response":[{"messageid":"message-fixture","mobileno":"15552223333","status":"1701"}]}""" :
                    $$"""{"description":"{{Username}} {{Password}} {{Recipient}} {{Body}}"}""")
            };
        });
        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        // .NET defaults can redact all headers. Start with permissive host logging so
        // removing the provider's explicit redaction would expose the fixture and fail.
        services.AddHttpClient(HttpClientNames.RouteMobile).RedactLoggedHeaders(_ => false)
            .ConfigureHttpClient(client => client.DefaultRequestHeaders.Add("X-Credential-Fixture", Username));
        RegisterRouteMobile(services, fromConfiguration);
        services.AddHttpClient(HttpClientNames.RouteMobile).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = Body });

        result.Success.Should().Be(status == 200);
        handler.VerifyNoOutstandingExpectation();
        var logs = string.Join('\n', capture.Entries);
        // Positive controls prevent a disabled logger or an unused named client from making this pass.
        logs.Should().Contain("System.Net.Http.HttpClient.SmsBridge.RouteMobile");
        logs.Should().Contain("X-Credential-Fixture: *");
        logs.Should().NotContain(Username);
        logs.Should().NotContain(Password);
        logs.Should().NotContain($"{Username}:{Password}");
        logs.Should().NotContain(encodedCredentials);
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(Body);
        result.ErrorMessage.Should().NotContain(Username);
        result.ErrorMessage.Should().NotContain(Password);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("")]
    [InlineData("<html>proxy rate limit</html>")]
    [InlineData("null")]
    [InlineData("""{"type":"max-message-queue-size-exceeded","description":"Queue full"}""")]
    [InlineData("""{"id":"contradictory-message-id"}""")]
    public async Task SmsClient_DoesNotFailOverOnHttp429(string response)
    {
        using var primary = new MockHttpMessageHandler();
        var primaryRequest = primary.When(HttpMethod.Post, Endpoint)
            .Respond(HttpStatusCode.TooManyRequests, "application/json", response);
        using var fallback = new MockHttpMessageHandler();
        var fallbackRequest = fallback.When(HttpMethod.Post, "https://textbelt.com/text")
            .Respond("application/json", """{"success":true,"textId":"fallback-message"}""");
        var services = new ServiceCollection().AddLogging();
        RegisterRouteMobile(services, fromConfiguration: false, enableFailover: true)
            .UseTextbelt("fallback", options => options.ApiKey = "fallback-fixture");
        services.AddHttpClient(HttpClientNames.RouteMobile).ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient(HttpClientNames.Textbelt).ConfigurePrimaryHttpMessageHandler(() => fallback);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = Body });

        result.Success.Should().BeFalse();
        result.Provider.Should().Be("routemobile");
        result.ErrorCode.Should().Be("429");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
        primary.GetMatchCount(primaryRequest).Should().Be(1);
        fallback.GetMatchCount(fallbackRequest).Should().Be(0);
        fallback.GetMatchCount(fallback.Fallback).Should().Be(0);
    }

    [Fact]
    public async Task SmsClient_FailoverIsConfiguredAndWorksForPreSubmissionDnsFailure()
    {
        using var primary = new DnsFailureHandler();
        using var fallback = new MockHttpMessageHandler();
        fallback.Expect(HttpMethod.Post, "https://textbelt.com/text")
            .Respond("application/json", """{"success":true,"textId":"fallback-message"}""");
        var services = new ServiceCollection().AddLogging();
        RegisterRouteMobile(services, fromConfiguration: false, enableFailover: true)
            .UseTextbelt("fallback", options => options.ApiKey = "fallback-fixture");
        services.AddHttpClient(HttpClientNames.RouteMobile).ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient(HttpClientNames.Textbelt).ConfigurePrimaryHttpMessageHandler(() => fallback);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = Body });

        result.Success.Should().BeTrue();
        result.Provider.Should().Be("fallback");
        fallback.VerifyNoOutstandingExpectation();
    }

    private static SmsBridgeBuilder RegisterRouteMobile(IServiceCollection services, bool fromConfiguration,
        bool enableFailover = false)
    {
        if (fromConfiguration)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SmsBridge:DefaultProvider"] = "routemobile",
                ["SmsBridge:Providers:routemobile:Type"] = "RouteMobile",
                ["SmsBridge:Providers:routemobile:Username"] = Username,
                ["SmsBridge:Providers:routemobile:Password"] = Password,
                ["SmsBridge:Providers:routemobile:From"] = "MyApp"
            }).Build();
            return services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        }

        return services.AddSmsBridge(options =>
        {
            options.DefaultProvider = "routemobile";
            options.EnableFailover = enableFailover;
            options.FailoverProvider = enableFailover ? "fallback" : null;
            options.Providers.Add("routemobile", new SmsProviderOptions { Type = SmsProviderType.RouteMobile });
            if (enableFailover)
                options.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
        }).UseRouteMobile("routemobile", options =>
        {
            options.Username = Username;
            options.Password = Password;
            options.From = "MyApp";
        });
    }

    private sealed class DnsFailureHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken) => Task.FromException<HttpResponseMessage>(
            new HttpRequestException(HttpRequestError.NameResolutionError));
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
