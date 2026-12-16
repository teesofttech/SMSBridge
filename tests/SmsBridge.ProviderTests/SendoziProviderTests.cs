using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.Sendozi;

namespace SmsBridge.ProviderTests;

public sealed class SendoziProviderTests
{
    private const string Endpoint = "https://api.sendozi.com/v1/sms/send";
    private const string ApiKey = "sk_test_fixture_key_123";
    private const string Recipient = "+2348012345678";
    private const string MessageBody = "Hello from SMSBridge 🌍";

    [Theory]
    [InlineData(null, "MyBrand", "transactional")]
    [InlineData("Override", "Override", "promotional")]
    public async Task Send_PostsDocumentedJsonWithBearerAuthAndIdempotencyKey(string? from, string sender, string route)
    {
        using var handler = new MockHttpMessageHandler();
        string? scheme = null, parameter = null, mediaType = null, body = null, idempotencyKey = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            scheme = request.Headers.Authorization?.Scheme;
            parameter = request.Headers.Authorization?.Parameter;
            idempotencyKey = request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null;
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent(SendoziResponseMapperTests.Queued) };
        });

        var result = await Create(handler, route).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = from });

        scheme.Should().Be("Bearer");
        parameter.Should().Be(ApiKey);
        idempotencyKey.Should().MatchRegex("^[0-9a-f]{32}$");
        mediaType.Should().Be("application/json");
        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("sender", "recipient", "message", "route");
        root.GetProperty("sender").GetString().Should().Be(sender);
        root.GetProperty("recipient").GetString().Should().Be(Recipient);
        root.GetProperty("message").GetString().Should().Be(MessageBody);
        root.GetProperty("route").GetString().Should().Be(route);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("msg_4c1e7a2b9d0f3e65");
        result.Status.Should().Be(SmsDeliveryStatus.Queued);
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task Send_UsesAFreshIdempotencyKeyForEveryRequest()
    {
        using var handler = new MockHttpMessageHandler();
        var keys = new List<string>();
        handler.When(HttpMethod.Post, Endpoint).Respond(request =>
        {
            keys.Add(request.Headers.GetValues("Idempotency-Key").Single());
            return new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent(SendoziResponseMapperTests.Queued) };
        });
        var provider = Create(handler);
        await provider.SendAsync(Message());
        await provider.SendAsync(Message());
        keys.Should().HaveCount(2).And.OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData(400, """{"success":false,"error":{"code":"invalid_recipient","message":"private"}}""", false, false, "invalid_recipient")]
    [InlineData(403, """{"success":false,"error":{"code":"insufficient_balance","message":"private"}}""", false, false, "insufficient_balance")]
    [InlineData(429, """{"success":false,"error":{"code":"rate_limit_exceeded"}}""", true, false, "rate_limit_exceeded")]
    [InlineData(202, "<html>private</html>", false, true, null)]
    [InlineData(503, "<html>private</html>", true, true, "503")]
    public async Task Send_HandlesErrorsAndMalformedResponses(int status, string body, bool transient, bool ambiguous, string? code)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, "application/json", body);
        var result = await Create(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("private");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public async Task Send_ClassifiesTransportFailures(bool dns)
    {
        using var handler = new MockHttpMessageHandler();
        handler.When("*").Throw(new HttpRequestException(dns ? HttpRequestError.NameResolutionError : HttpRequestError.ConnectionError));
        var result = await Create(handler).SendAsync(Message());
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().Be(!dns);
    }

    [Fact]
    public async Task Send_TimeoutIsTransientAndUncertain()
    {
        using var handler = new MockHttpMessageHandler();
        handler.When("*").Throw(new TaskCanceledException());
        var result = await Create(handler).SendAsync(Message());
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Fact]
    public async Task Send_PropagatesCallerCancellation()
    {
        using var handler = new MockHttpMessageHandler();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var act = () => Create(handler).SendAsync(Message(), cancellation.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    // Sendozi accepts Nigerian mobile numbers only: 070, 071, 080, 081, 090 and 091, excluding 0700 and 0800.
    [Theory]
    [InlineData("+2347012345678")]
    [InlineData("+2347112345678")]
    [InlineData("+2348112345678")]
    [InlineData("+2349012345678")]
    [InlineData("+2349112345678")]
    [InlineData("2348012345678")]
    public async Task Send_AcceptsNigerianMobileNumbers(string to)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond(HttpStatusCode.Accepted, "application/json", SendoziResponseMapperTests.Queued);
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = "Hi" });
        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("08012345678", "Hi", null, "invalid_recipient")]
    [InlineData("+447700900123", "Hi", null, "invalid_recipient")]
    [InlineData("+2347001234567", "Hi", null, "invalid_recipient")]
    [InlineData("+2348001234567", "Hi", null, "invalid_recipient")]
    [InlineData("+2348212345678", "Hi", null, "invalid_recipient")]
    [InlineData("+234801234567", "Hi", null, "invalid_recipient")]
    [InlineData("+2348012345678,+2348012345679", "Hi", null, "invalid_recipient")]
    [InlineData(Recipient, "Hi", " MyBrand", "invalid_sender")]
    [InlineData(Recipient, "Hi", "TwelveChars1", "invalid_sender")]
    [InlineData(Recipient, " ", null, "invalid_message")]
    public async Task Send_InvalidInputDoesNotSend(string to, string body, string? from, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(null, "MyBrand", "transactional")]
    [InlineData("key with space", "MyBrand", "transactional")]
    [InlineData("Bearer key", "MyBrand", "transactional")]
    [InlineData(ApiKey, null, "transactional")]
    [InlineData(ApiKey, " MyBrand", "transactional")]
    [InlineData(ApiKey, "TwelveChars1", "transactional")]
    [InlineData(ApiKey, "MyBrand", null)]
    [InlineData(ApiKey, "MyBrand", "dnd")]
    public void Registration_RejectsInvalidSettings(string? key, string? sender, string? route)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "sendozi");
        var act = () => builder.UseSendozi("sendozi", o => { o.ApiKey = key; o.Sender = sender; o.Route = route; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Theory]
    [InlineData("transactional")] [InlineData("promotional")] [InlineData("Transactional")]
    public void Registration_AcceptsDocumentedRoutes(string route)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "sendozi");
        var act = () => builder.UseSendozi("sendozi", o => { o.ApiKey = ApiKey; o.Sender = "MyBrand"; o.Route = route; });
        act.Should().NotThrow();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "sendozi";
            o.Providers["sendozi"] = new SmsProviderOptions { Type = SmsProviderType.Sendozi };
        }).UseSendozi("sendozi", o => { o.ApiKey = ApiKey; o.Sender = "MyBrand"; o.Route = "transactional"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.Sendozi);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.Sendozi");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationSendsRoute()
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent(SendoziResponseMapperTests.Queued) };
        });
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "sendozi",
            ["SmsBridge:Providers:sendozi:Type"] = "Sendozi",
            ["SmsBridge:Providers:sendozi:ApiKey"] = ApiKey,
            ["SmsBridge:Providers:sendozi:Sender"] = "ConfigBrand",
            ["SmsBridge:Providers:sendozi:Route"] = "Promotional"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.Sendozi").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("sender").GetString().Should().Be("ConfigBrand");
        json.RootElement.GetProperty("route").GetString().Should().Be("promotional");
    }

    [Theory]
    [InlineData(400, """{"success":false,"error":{"code":"invalid_request","message":"sk_test_fixture_key_123 +2348012345678 private body"}}""", false)]
    [InlineData(500, "private body", true)]
    public async Task SendAsync_RegisteredClientRedactsLogsAndSuppressesUnsafeFailover(int httpStatus, string body, bool ambiguous)
    {
        using var primary = new MockHttpMessageHandler();
        using var fallback = new MockHttpMessageHandler();
        primary.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)httpStatus, "application/json", body);

        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddSmsBridge(o =>
            {
                o.DefaultProvider = "sendozi";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("sendozi", new SmsProviderOptions { Type = SmsProviderType.Sendozi });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseSendozi("sendozi", o => { o.ApiKey = ApiKey; o.Sender = "MyBrand"; o.Route = "transactional"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.Sendozi").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("sendozi");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(ApiKey);
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
        logs.Should().Contain("Authorization: *");
    }

    private static SmsMessage Message() => new() { To = Recipient, Body = "Hello" };

    private static SendoziSmsProvider Create(MockHttpMessageHandler handler, string route = "transactional")
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Sendozi").Returns(_ => handler.ToHttpClient());
        return new SendoziSmsProvider("sendozi", new SendoziOptions { ApiKey = ApiKey, Sender = "MyBrand", Route = route }, factory);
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
                Func<TState, Exception?, string> formatter) =>
                entries.Enqueue(category + ": " + formatter(state, exception));
        }
    }
}
