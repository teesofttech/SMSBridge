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
using SmsBridge.Providers.Sendchamp;

namespace SmsBridge.ProviderTests;

public sealed class SendchampProviderTests
{
    private const string Endpoint = "https://api.sendchamp.com/api/v1/sms/send";
    private const string ApiKey = "sendchamp_live_fixture_key";
    private const string Recipient = "+2348012345678";
    private const string MessageBody = "Hello from SMSBridge 🌍";

    [Theory]
    [InlineData(null, "Sendchamp", "non_dnd")]
    [InlineData("MyBrand", "MyBrand", "dnd")]
    public async Task Send_PostsDocumentedJsonWithBearerAuth(string? from, string sender, string route)
    {
        using var handler = new MockHttpMessageHandler();
        string? scheme = null, parameter = null, mediaType = null, body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            scheme = request.Headers.Authorization?.Scheme;
            parameter = request.Headers.Authorization?.Parameter;
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(SendchampResponseMapperTests.Processing) };
        });

        var result = await Create(handler, route).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = from });

        scheme.Should().Be("Bearer");
        parameter.Should().Be(ApiKey);
        mediaType.Should().Be("application/json");
        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("to", "message", "sender_name", "route");
        root.GetProperty("to").EnumerateArray().Select(e => e.GetString()).Should().Equal("2348012345678");
        root.GetProperty("message").GetString().Should().Be(MessageBody);
        root.GetProperty("sender_name").GetString().Should().Be(sender);
        root.GetProperty("route").GetString().Should().Be(route);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("MN-SMS-ad51fcd1-8257-4fc5-b6df-11cf2ddcdfac");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(403, """{"code":403 "error": " insufficient funds", "status": "error"}""", false, false, "403")]
    [InlineData(401, "Unauthenticated private", false, false, "401")]
    [InlineData(429, "{}", true, false, "429")]
    [InlineData(200, "<html>private</html>", false, true, null)]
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

    [Theory]
    [InlineData("08012345678", "Hi", null, "invalid_recipient")]
    [InlineData("+2348012345678,+2348012345679", "Hi", null, "invalid_recipient")]
    [InlineData(Recipient, "Hi", " MyBrand", "invalid_sender")]
    [InlineData(Recipient, " ", null, "invalid_message")]
    public async Task Send_InvalidInputDoesNotSend(string to, string body, string? from, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(null, "Sendchamp", "non_dnd")]
    [InlineData("key with space", "Sendchamp", "non_dnd")]
    [InlineData("Bearer key", "Sendchamp", "non_dnd")]
    [InlineData(ApiKey, null, "non_dnd")]
    [InlineData(ApiKey, "Sendchamp ", "non_dnd")]
    [InlineData(ApiKey, "Sendchamp", "premium")]
    [InlineData(ApiKey, "Sendchamp", null)]
    public void Registration_RejectsInvalidSettings(string? key, string? sender, string? route)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "champ");
        var act = () => builder.UseSendchamp("champ", o => { o.ApiKey = key; o.Sender = sender; o.Route = route; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Theory]
    [InlineData("dnd")] [InlineData("non_dnd")] [InlineData("international")] [InlineData("DND")]
    public void Registration_AcceptsDocumentedRoutes(string route)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "champ");
        var act = () => builder.UseSendchamp("champ", o => { o.ApiKey = ApiKey; o.Sender = "Sendchamp"; o.Route = route; });
        act.Should().NotThrow();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "champ";
            o.Providers["champ"] = new SmsProviderOptions { Type = SmsProviderType.Sendchamp };
        }).UseSendchamp("champ", o => { o.ApiKey = ApiKey; o.Sender = "Sendchamp"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.Sendchamp);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.Sendchamp");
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
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(SendchampResponseMapperTests.Processing) };
        });
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "champ",
            ["SmsBridge:Providers:champ:Type"] = "Sendchamp",
            ["SmsBridge:Providers:champ:ApiKey"] = ApiKey,
            ["SmsBridge:Providers:champ:Sender"] = "Sendchamp",
            ["SmsBridge:Providers:champ:Route"] = "International"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.Sendchamp").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("route").GetString().Should().Be("international");
    }

    [Theory]
    [InlineData(400, """{"status":"failed","errors":"sendchamp_live_fixture_key +2348012345678 private body"}""", false)]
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
                o.DefaultProvider = "champ";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("champ", new SmsProviderOptions { Type = SmsProviderType.Sendchamp });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseSendchamp("champ", o => { o.ApiKey = ApiKey; o.Sender = "Sendchamp"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.Sendchamp").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("champ");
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

    private static SendchampSmsProvider Create(MockHttpMessageHandler handler, string route = "non_dnd")
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Sendchamp").Returns(handler.ToHttpClient());
        return new SendchampSmsProvider("champ", new SendchampOptions { ApiKey = ApiKey, Sender = "Sendchamp", Route = route }, factory);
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
