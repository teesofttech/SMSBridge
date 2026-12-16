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
using SmsBridge.Providers.Clickatell;

namespace SmsBridge.ProviderTests;

public sealed class ClickatellProviderTests
{
    private const string Endpoint = "https://platform.clickatell.com/v1/message";
    private const string ApiKey = "clickatell_fixture_key-123";
    private const string Recipient = "+27821234567";
    private const string MessageBody = "Hello from SMSBridge 🌍";

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("+15550001111", null, "15550001111")]
    [InlineData(null, "+15550002222", "15550002222")]
    [InlineData("+15550001111", "+15550002222", "15550002222")]
    [InlineData("15550001111", null, "15550001111")]
    [InlineData("MyBrand", null, "MyBrand")]
    public async Task Send_PostsOneApiJsonWithRawAuthorizationKey(string? configuredFrom, string? messageFrom, string? expectedFrom)
    {
        using var handler = new MockHttpMessageHandler();
        string? authorization = null, mediaType = null, body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            authorization = request.Headers.TryGetValues("Authorization", out var values) ? values.Single() : null;
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent(ClickatellResponseMapperTests.Accepted) };
        });

        var result = await Create(handler, configuredFrom).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = messageFrom });

        authorization.Should().Be(ApiKey);
        mediaType.Should().Be("application/json");
        using var json = JsonDocument.Parse(body!);
        json.RootElement.EnumerateObject().Select(p => p.Name).Should().Equal("messages");
        var message = json.RootElement.GetProperty("messages").EnumerateArray().Should().ContainSingle().Subject;
        var expectedFields = expectedFrom is null
            ? new[] { "channel", "to", "content" }
            : new[] { "channel", "to", "content", "from" };
        message.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(expectedFields);
        message.GetProperty("channel").GetString().Should().Be("sms");
        message.GetProperty("to").GetString().Should().Be("27821234567");
        message.GetProperty("content").GetString().Should().Be(MessageBody);
        if (expectedFrom is not null)
            message.GetProperty("from").GetString().Should().Be(expectedFrom);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("1d2f3a4b5c6d7e8f9a0b1c2d3e4f5a6b");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(400, """{"messages":[{"accepted":false,"error":{"code":25,"description":"Invalid recipient address: private"}}]}""", false, false, "25")]
    [InlineData(401, """{"error":{"code":1,"description":"private"}}""", false, false, "1")]
    [InlineData(400, """{"error":{"code":43,"description":"Rate limit"}}""", true, false, "43")]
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

    [Theory]
    [InlineData("0821234567", "Hi", null, "invalid_recipient")]
    [InlineData("+27821234567,+27821234568", "Hi", null, "invalid_recipient")]
    [InlineData("+278212", "Hi", null, "invalid_recipient")]
    [InlineData(Recipient, "Hi", " +15550001111", "invalid_sender")]
    [InlineData(Recipient, " ", null, "invalid_message")]
    public async Task Send_InvalidInputDoesNotSend(string to, string body, string? from, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(" ", null)]
    [InlineData("key with space", null)]
    [InlineData("Bearer key", null)]
    [InlineData(ApiKey, " +15550001111")]
    public void Registration_RejectsInvalidSettings(string? key, string? from)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "clickatell");
        var act = () => builder.UseClickatell("clickatell", o => { o.ApiKey = key; o.From = from; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Theory]
    [InlineData("")] [InlineData("  ")]
    public async Task Registration_TreatsBlankFromAsUnset(string from)
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent(ClickatellResponseMapperTests.Accepted) };
        });
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "clickatell";
            o.Providers["clickatell"] = new SmsProviderOptions { Type = SmsProviderType.Clickatell };
        }).UseClickatell("clickatell", o => { o.ApiKey = ApiKey; o.From = from; });
        services.AddHttpClient("SmsBridge.Clickatell").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("messages")[0].TryGetProperty("from", out _).Should().BeFalse();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "clickatell";
            o.Providers["clickatell"] = new SmsProviderOptions { Type = SmsProviderType.Clickatell };
        }).UseClickatell("clickatell", o => o.ApiKey = ApiKey);
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.Clickatell);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.Clickatell");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationSendsFrom()
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent(ClickatellResponseMapperTests.Accepted) };
        });
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "clickatell",
            ["SmsBridge:Providers:clickatell:Type"] = "Clickatell",
            ["SmsBridge:Providers:clickatell:ApiKey"] = ApiKey,
            ["SmsBridge:Providers:clickatell:From"] = "+15550001111"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.Clickatell").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("messages")[0].GetProperty("from").GetString().Should().Be("15550001111");
    }

    [Theory]
    [InlineData(400, """{"messages":[{"accepted":false,"error":{"code":25,"description":"clickatell_fixture_key-123 +27821234567 private body"}}]}""", false)]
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
                o.DefaultProvider = "clickatell";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("clickatell", new SmsProviderOptions { Type = SmsProviderType.Clickatell });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseClickatell("clickatell", o => o.ApiKey = ApiKey)
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.Clickatell").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("clickatell");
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

    private static ClickatellSmsProvider Create(MockHttpMessageHandler handler, string? from = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Clickatell").Returns(handler.ToHttpClient());
        return new ClickatellSmsProvider("clickatell", new ClickatellOptions { ApiKey = ApiKey, From = from }, factory);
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
