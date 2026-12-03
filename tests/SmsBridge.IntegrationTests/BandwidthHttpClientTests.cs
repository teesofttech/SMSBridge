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

public sealed class BandwidthHttpClientTests
{
    private const string Endpoint = "https://messaging.bandwidth.com/api/v2/users/9900000/messages";
    private const string Username = "bandwidth-user-fixture";
    private const string Password = "bandwidth-password-fixture";
    private const string Recipient = "+15552223333";
    private const string Body = "Private SMS fixture";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RegisteredHandler_DisablesAutomaticRedirects(bool fromConfiguration)
    {
        var services = new ServiceCollection().AddLogging();
        RegisterBandwidth(services, fromConfiguration);
        using var provider = services.BuildServiceProvider();
        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>()
            .CreateHandler(HttpClientNames.Bandwidth);
        while (handler is DelegatingHandler delegating)
            handler = delegating.InnerHandler!;

        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Theory]
    [InlineData(false, 202)]
    [InlineData(true, 202)]
    [InlineData(false, 429)]
    [InlineData(true, 429)]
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
                Content = new StringContent(status == 202 ? """{"id":"message-fixture"}""" :
                    $$"""{"description":"{{Username}} {{Password}} {{Recipient}} {{Body}}"}""")
            };
        });
        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        // .NET defaults can redact all headers. Start with permissive host logging so
        // removing the provider's explicit redaction would expose the fixture and fail.
        services.AddHttpClient(HttpClientNames.Bandwidth).RedactLoggedHeaders(_ => false);
        RegisterBandwidth(services, fromConfiguration);
        services.AddHttpClient(HttpClientNames.Bandwidth).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = Body });

        result.Success.Should().Be(status == 202);
        handler.VerifyNoOutstandingExpectation();
        var logs = string.Join('\n', capture.Entries);
        // Positive controls prevent a disabled logger or an unused named client from making this pass.
        logs.Should().Contain("System.Net.Http.HttpClient.SmsBridge.Bandwidth");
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
        RegisterBandwidth(services, fromConfiguration: false, enableFailover: true)
            .UseTextbelt("fallback", options => options.ApiKey = "fallback-fixture");
        services.AddHttpClient(HttpClientNames.Bandwidth).ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient(HttpClientNames.Textbelt).ConfigurePrimaryHttpMessageHandler(() => fallback);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = Body });

        result.Success.Should().BeFalse();
        result.Provider.Should().Be("bandwidth");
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
        RegisterBandwidth(services, fromConfiguration: false, enableFailover: true)
            .UseTextbelt("fallback", options => options.ApiKey = "fallback-fixture");
        services.AddHttpClient(HttpClientNames.Bandwidth).ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient(HttpClientNames.Textbelt).ConfigurePrimaryHttpMessageHandler(() => fallback);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = Body });

        result.Success.Should().BeTrue();
        result.Provider.Should().Be("fallback");
        fallback.VerifyNoOutstandingExpectation();
    }

    private static SmsBridgeBuilder RegisterBandwidth(IServiceCollection services, bool fromConfiguration,
        bool enableFailover = false)
    {
        if (fromConfiguration)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SmsBridge:DefaultProvider"] = "bandwidth",
                ["SmsBridge:Providers:bandwidth:Type"] = "Bandwidth",
                ["SmsBridge:Providers:bandwidth:AccountId"] = "9900000",
                ["SmsBridge:Providers:bandwidth:Username"] = Username,
                ["SmsBridge:Providers:bandwidth:Password"] = Password,
                ["SmsBridge:Providers:bandwidth:ApplicationId"] = "application-fixture",
                ["SmsBridge:Providers:bandwidth:From"] = "+15551113333"
            }).Build();
            return services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        }

        return services.AddSmsBridge(options =>
        {
            options.DefaultProvider = "bandwidth";
            options.EnableFailover = enableFailover;
            options.FailoverProvider = enableFailover ? "fallback" : null;
            options.Providers.Add("bandwidth", new SmsProviderOptions { Type = SmsProviderType.Bandwidth });
            if (enableFailover)
                options.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
        }).UseBandwidth("bandwidth", options =>
        {
            options.AccountId = "9900000";
            options.Username = Username;
            options.Password = Password;
            options.ApplicationId = "application-fixture";
            options.From = "+15551113333";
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
