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

public sealed class SmsPortalHttpClientTests
{
    private const string Endpoint = "https://rest.smsportal.com/v3/BulkMessages";
    private const string ApiSecret = "smsportal-api-secret-fixture";
    private const string SenderName = "SMSBRG";
    private const string Recipient = "+27820000000";
    private const string Body = "Private SMS fixture";

    [Theory]
    [InlineData(false, 200)]
    [InlineData(true, 200)]
    [InlineData(false, 401)]
    [InlineData(true, 401)]
    public async Task RegisteredClient_KeepsTheApiSecretAndMessageOutOfTraceLogs(
        bool fromConfiguration, int status)
    {
        using var handler = new MockHttpMessageHandler();
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes("client:" + ApiSecret));
        handler.Expect(HttpMethod.Post, "https://rest.smsportal.com/Authentication")
            .WithHeaders("Authorization", "Basic " + basic)
            .Respond("application/json", """{"token":"private-token-fixture","schema":"Bearer","expiresInMinutes":1440}""");
        handler.Expect(HttpMethod.Post, Endpoint)
            .WithHeaders("Authorization", "Bearer private-token-fixture")
            .Respond((HttpStatusCode)status, "application/json", status == 200
                ? """{"statusCode":0,"errors":[],"sendResponse":{"eventId":424242,"messages":1,"errorReport":{"faults":[]}}}"""
                : $$"""{"errors":[{"errorMessage":"{{ApiSecret}} {{Recipient}} {{Body}}"}]}""");
        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        // .NET defaults can redact all headers. Start with permissive host logging so
        // removing the provider's explicit redaction would expose the fixture and fail.
        services.AddHttpClient(HttpClientNames.SmsPortal).RedactLoggedHeaders(_ => false);
        RegisterSmsPortal(services, fromConfiguration);
        services.AddHttpClient(HttpClientNames.SmsPortal).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = Body });

        result.Success.Should().Be(status == 200);
        if (status == 200) result.ProviderMessageId.Should().Be("424242");
        handler.VerifyNoOutstandingExpectation();
        var logs = string.Join('\n', capture.Entries);
        // Positive controls prevent a disabled logger or an unused named client from making this pass.
        logs.Should().Contain("System.Net.Http.HttpClient.SmsBridge.SmsPortal");
        logs.Should().NotContain(ApiSecret);
        logs.Should().NotContain(basic);
        logs.Should().NotContain("private-token-fixture");
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(Body);
        result.ErrorMessage.Should().NotContain(ApiSecret);
        result.ErrorMessage.Should().NotContain(Recipient);
        result.ErrorMessage.Should().NotContain(Body);
    }

    [Theory]
    [InlineData(true, 503, true, false)]
    [InlineData(false, 429, true, false)]
    [InlineData(false, 503, false, false)]
    [InlineData(true, 200, true, true)]
    [InlineData(false, 200, false, true)]
    public async Task RegisteredClient_OnlyFailsOverWhenSubmissionIsKnownSafe(bool authentication, int status, bool fallbackExpected, bool invalidCharset)
    {
        using var portal = new MockHttpMessageHandler();
        if (!authentication)
            portal.Expect(HttpMethod.Post, "https://rest.smsportal.com/Authentication")
                .Respond("application/json", """{"token":"token-fixture","schema":"Bearer","expiresInMinutes":1440}""");
        portal.Expect(HttpMethod.Post, authentication ? "https://rest.smsportal.com/Authentication" : Endpoint)
            .Respond(_ =>
            {
                var content = new StringContent(authentication
                    ? """{"token":"token-fixture","schema":"Bearer","expiresInMinutes":1440}"""
                    : """{"statusCode":0,"errors":[],"sendResponse":{"eventId":424242,"messages":1,"errorReport":{"faults":[]}}}""",
                    Encoding.UTF8, "application/json");
                if (invalidCharset) content.Headers.ContentType!.CharSet = "unknown-review-charset";
                return new HttpResponseMessage((HttpStatusCode)status) { Content = content };
            });
        using var fallback = new MockHttpMessageHandler();
        var fallbackRequest = fallback.When("https://rest.nexmo.com/sms/json")
            .Respond("application/json", """{"messages":[{"status":"0","message-id":"fallback-id"}]}""");
        var services = new ServiceCollection();
        services.AddLogging();
        RegisterSmsPortal(services, false).UseVonage("fallback", options =>
        {
            options.ApiKey = "key";
            options.ApiSecret = "secret";
            options.From = "SMSBRG";
        });
        services.Configure<SmsBridgeOptions>(options =>
        {
            options.EnableFailover = true;
            options.FailoverProvider = "fallback";
            options.Providers["fallback"] = new SmsProviderOptions { Type = SmsProviderType.Vonage };
        });
        services.AddHttpClient(HttpClientNames.SmsPortal).ConfigurePrimaryHttpMessageHandler(() => portal);
        services.AddHttpClient(HttpClientNames.Vonage).ConfigurePrimaryHttpMessageHandler(() => fallback);
        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = Body });
        result.Success.Should().Be(fallbackExpected);
        result.Provider.Should().Be(fallbackExpected ? "fallback" : "smsportal");
        fallback.GetMatchCount(fallbackRequest).Should().Be(fallbackExpected ? 1 : 0);
        portal.VerifyNoOutstandingExpectation();
    }

    private static SmsBridgeBuilder RegisterSmsPortal(IServiceCollection services, bool fromConfiguration)
    {
        if (fromConfiguration)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SmsBridge:DefaultProvider"] = "smsportal",
                ["SmsBridge:Providers:smsportal:Type"] = "SmsPortal",
                ["SmsBridge:Providers:smsportal:ClientId"] = "client",
                ["SmsBridge:Providers:smsportal:ApiSecret"] = ApiSecret,
                ["SmsBridge:Providers:smsportal:From"] = SenderName
            }).Build();
            return services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        }

        return services.AddSmsBridge(options =>
        {
            options.DefaultProvider = "smsportal";
            options.Providers.Add("smsportal", new SmsProviderOptions { Type = SmsProviderType.SmsPortal });
        }).UseSmsPortal("smsportal", options =>
        {
            options.ApiSecret = ApiSecret;
            options.ClientId = "client";
            options.From = SenderName;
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
