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
using SmsBridge.Providers.SmsLive247;

namespace SmsBridge.ProviderTests;

public sealed class SmsLive247ProviderTests
{
    private const string Endpoint = "https://api.smslive247.com/api/v5/sms";
    private const string ApiKey = "MA-fc3bd57e-cbe6-4894-8f52-ec59d20fa807";
    private const string Recipient = "+2348012345678";
    private const string MessageBody = "Hello from SMSBridge 🌍";

    [Theory]
    [InlineData(null, "MyBrand")]
    [InlineData("Override", "Override")]
    public async Task Send_PostsDocumentedJsonWithBearerAuth(string? from, string sender)
    {
        using var handler = new MockHttpMessageHandler();
        string? scheme = null, parameter = null, mediaType = null, body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            scheme = request.Headers.Authorization?.Scheme;
            parameter = request.Headers.Authorization?.Parameter;
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(SmsLive247ResponseMapperTests.Sent) };
        });

        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = from });

        scheme.Should().Be("Bearer");
        parameter.Should().Be(ApiKey);
        mediaType.Should().Be("application/json");
        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("senderID", "messageText", "phoneNumber");
        root.GetProperty("senderID").GetString().Should().Be(sender);
        root.GetProperty("messageText").GetString().Should().Be(MessageBody);
        root.GetProperty("phoneNumber").GetString().Should().Be("2348012345678");
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("a3f1c2d4-5e6f-4a7b-8c9d-0e1f2a3b4c5d");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(401, """{"code":401,"message":"private","errors":[]}""", false, false, "401")]
    [InlineData(400, """{"code":400,"message":"private"}""", false, false, "400")]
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
    [InlineData(null, "MyBrand")]
    [InlineData("key with space", "MyBrand")]
    [InlineData("Bearer key", "MyBrand")]
    [InlineData(ApiKey, null)]
    [InlineData(ApiKey, " MyBrand")]
    public void Registration_RejectsInvalidSettings(string? key, string? senderId)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "live");
        var act = () => builder.UseSmsLive247("live", o => { o.ApiKey = key; o.SenderId = senderId; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "live";
            o.Providers["live"] = new SmsProviderOptions { Type = SmsProviderType.SmsLive247 };
        }).UseSmsLive247("live", o => { o.ApiKey = ApiKey; o.SenderId = "MyBrand"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.SmsLive247);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.SmsLive247");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationSendsSenderId()
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(SmsLive247ResponseMapperTests.Sent) };
        });
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "live",
            ["SmsBridge:Providers:live:Type"] = "SmsLive247",
            ["SmsBridge:Providers:live:ApiKey"] = ApiKey,
            ["SmsBridge:Providers:live:SenderId"] = "ConfigBrand"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.SmsLive247").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("senderID").GetString().Should().Be("ConfigBrand");
    }

    [Theory]
    [InlineData(400, """{"code":400,"message":"MA-fc3bd57e-cbe6-4894-8f52-ec59d20fa807 +2348012345678 private body"}""", false)]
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
                o.DefaultProvider = "live";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("live", new SmsProviderOptions { Type = SmsProviderType.SmsLive247 });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseSmsLive247("live", o => { o.ApiKey = ApiKey; o.SenderId = "MyBrand"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.SmsLive247").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("live");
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

    private static SmsLive247SmsProvider Create(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.SmsLive247").Returns(handler.ToHttpClient());
        return new SmsLive247SmsProvider("live", new SmsLive247Options { ApiKey = ApiKey, SenderId = "MyBrand" }, factory);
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
