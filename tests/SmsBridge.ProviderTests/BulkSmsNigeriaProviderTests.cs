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
using SmsBridge.Providers.BulkSmsNigeria;

namespace SmsBridge.ProviderTests;

public sealed class BulkSmsNigeriaProviderTests
{
    private const string Production = "https://www.bulksmsnigeria.com/api/v2/sms";
    private const string Sandbox = "https://www.bulksmsnigeria.com/api/sandbox/v2/sms";
    private const string Token = "fixture-token-123";
    private const string Recipient = "+2348012345678";
    private const string MessageBody = "Hello from SMSBridge";

    [Theory]
    [InlineData(false, Production, null, "SMSBridge")]
    [InlineData(true, Sandbox, "MyBrand", "MyBrand")]
    public async Task Send_PostsJsonWithBearerAuth(bool sandbox, string endpoint, string? from, string sender)
    {
        using var handler = new MockHttpMessageHandler();
        string? scheme = null, parameter = null, accept = null, mediaType = null, body = null;
        handler.Expect(HttpMethod.Post, endpoint).Respond(async request =>
        {
            scheme = request.Headers.Authorization?.Scheme;
            parameter = request.Headers.Authorization?.Parameter;
            accept = request.Headers.Accept.ToString();
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(BulkSmsNigeriaResponseMapperTests.Accepted) };
        });

        var result = await Create(handler, sandbox: sandbox).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = from });

        scheme.Should().Be("Bearer");
        parameter.Should().Be(Token);
        accept.Should().Be("application/json");
        mediaType.Should().Be("application/json");
        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("from", "to", "body");
        root.GetProperty("from").GetString().Should().Be(sender);
        root.GetProperty("to").GetString().Should().Be("2348012345678");
        root.GetProperty("body").GetString().Should().Be(MessageBody);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("9b2f6c1e-4d3a-4f7e-8a1b-2c3d4e5f6a7b");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task Send_IncludesOptionalGatewayCallbackAndUnicode()
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Production).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(BulkSmsNigeriaResponseMapperTests.Accepted) };
        });

        var result = await Create(handler, gateway: "otp", callback: "https://example.com/sms/callback?secret=x")
            .SendAsync(new SmsMessage { To = Recipient, Body = "Ẹ kú àbọ̀ 🌍" });

        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        root.GetProperty("gateway").GetString().Should().Be("otp");
        root.GetProperty("callback_url").GetString().Should().Be("https://example.com/sms/callback?secret=x");
        // unicode=false (the default) strips emoji, so non-GSM text must opt in.
        root.GetProperty("unicode").GetBoolean().Should().BeTrue();
        root.GetProperty("body").GetString().Should().Be("Ẹ kú àbọ̀ 🌍");
        result.Success.Should().BeTrue();
    }

    [Theory]
    [InlineData("Café £5 Ñoño", true)]   // GSM-7 accents and £ are still flattened without unicode
    [InlineData("Hello plain ASCII {ok}", false)]
    public async Task Send_OptsIntoUnicodeForAnyNonAsciiText(string text, bool unicode)
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Production).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(BulkSmsNigeriaResponseMapperTests.Accepted) };
        });
        await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = text });
        using var json = JsonDocument.Parse(body!);
        json.RootElement.TryGetProperty("unicode", out var flag).Should().Be(unicode);
        if (unicode)
            flag.GetBoolean().Should().BeTrue();
        json.RootElement.GetProperty("body").GetString().Should().Be(text);
    }

    [Theory]
    [InlineData(200, "text/html", "<html>private</html>", false, true)]
    [InlineData(401, "application/json", """{"status":"error","code":"BSNG-1000","message":"private"}""", false, false)]
    [InlineData(402, "application/json", """{"status":"error","code":"BSNG-3000","message":"private"}""", false, false)]
    [InlineData(429, "application/json", """{"status":"error","code":"BSNG-4003","message":"private"}""", true, false)]
    [InlineData(500, "text/plain", "private", true, true)]
    public async Task Send_HandlesErrorsAndMalformedResponses(int status, string mediaType, string body, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Production).Respond((HttpStatusCode)status, mediaType, body);
        var result = await Create(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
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

    [Theory]
    [InlineData("08012345678", "Hi", null, "invalid_recipient")]
    [InlineData("+2348012345678,+2348012345679", "Hi", null, "invalid_recipient")]
    [InlineData("+234 801 234 5678", "Hi", null, "invalid_recipient")]
    [InlineData("+23480123456789012", "Hi", null, "invalid_recipient")]
    [InlineData(Recipient, "Hi", "TwelveChars1", "invalid_sender")]
    [InlineData(Recipient, "Hi", "MyApp ", "invalid_sender")]
    [InlineData(Recipient, " ", null, "invalid_message")]
    public async Task Send_InvalidInputDoesNotSend(string to, string body, string? from, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.IsTransientFailure.Should().BeFalse();
    }

    [Theory]
    [InlineData(null, "SMSBridge", null, null)]
    [InlineData("token with space", "SMSBridge", null, null)]
    [InlineData(Token, null, null, null)]
    [InlineData(Token, "TwelveChars1", null, null)]
    [InlineData(Token, " SMSBridge", null, null)]
    [InlineData(Token, "SMSBridge", "dual-backup", null)]
    [InlineData(Token, "SMSBridge", null, "http://example.com/cb")]
    [InlineData(Token, "SMSBridge", null, "/relative")]
    [InlineData(Token, "SMSBridge", null, "https://example.com/cb#frag")]
    public void Registration_RejectsInvalidSettings(string? token, string? from, string? gateway, string? callback)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "bsng");
        var act = () => builder.UseBulkSmsNigeria("bsng", o =>
        { o.ApiToken = token; o.From = from; o.Gateway = gateway; o.CallbackUrl = callback; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Theory]
    [InlineData("direct-refund")] [InlineData("international")] [InlineData("corporate")]
    [InlineData("direct-corporate")] [InlineData("otp")] [InlineData("OTP")] [InlineData(" Direct-Refund ")]
    public void Registration_AcceptsDocumentedGateways(string gateway)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "bsng");
        var act = () => builder.UseBulkSmsNigeria("bsng", o => { o.ApiToken = Token; o.From = "SMSBridge"; o.Gateway = gateway; });
        act.Should().NotThrow();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "bsng";
            o.Providers["bsng"] = new SmsProviderOptions { Type = SmsProviderType.BulkSmsNigeria };
        }).UseBulkSmsNigeria("bsng", o => { o.ApiToken = Token; o.From = "SMSBridge"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.BulkSmsNigeria);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.BulkSmsNigeria");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationUsesSandbox()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Sandbox).Respond("application/json", BulkSmsNigeriaResponseMapperTests.Accepted);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "bsng",
            ["SmsBridge:Providers:bsng:Type"] = "BulkSmsNigeria",
            ["SmsBridge:Providers:bsng:ApiToken"] = Token,
            ["SmsBridge:Providers:bsng:From"] = "SMSBridge",
            ["SmsBridge:Providers:bsng:UseSandbox"] = "true"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.BulkSmsNigeria").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(402, """{"status":"error","code":"BSNG-3000","message":"fixture-token-123 +2348012345678 private body"}""", false, false)]
    [InlineData(503, "fixture-token-123 private body", true, true)]
    public async Task SendAsync_RegisteredClientRedactsLogsAndHonoursFailoverSafety(
        int httpStatus, string body, bool transient, bool ambiguous)
    {
        using var primary = new MockHttpMessageHandler();
        using var fallback = new MockHttpMessageHandler();
        primary.Expect(HttpMethod.Post, Production).Respond((HttpStatusCode)httpStatus, "application/json", body);

        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddSmsBridge(o =>
            {
                o.DefaultProvider = "bsng";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("bsng", new SmsProviderOptions { Type = SmsProviderType.BulkSmsNigeria });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseBulkSmsNigeria("bsng", o => { o.ApiToken = Token; o.From = "SMSBridge"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.BulkSmsNigeria").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("bsng");
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(Token);
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
        logs.Should().Contain("Authorization: *");
    }

    private static SmsMessage Message() => new() { To = Recipient, Body = MessageBody };

    private static BulkSmsNigeriaSmsProvider Create(MockHttpMessageHandler handler, bool sandbox = false,
        string? gateway = null, string? callback = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.BulkSmsNigeria").Returns(handler.ToHttpClient());
        return new BulkSmsNigeriaSmsProvider("bsng", new BulkSmsNigeriaOptions
        {
            ApiToken = Token, From = "SMSBridge", Gateway = gateway, CallbackUrl = callback, UseSandbox = sandbox
        }, factory);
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
