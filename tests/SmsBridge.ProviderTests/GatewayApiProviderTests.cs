using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.GatewayApi;

namespace SmsBridge.ProviderTests;

public sealed class GatewayApiProviderTests
{
    private const string Key = "fixture-token";
    private const string Recipient = "+4512345678";
    private const string MessageBody = "Hello & goodbye 🌍";
    [Theory]
    [InlineData("https://messaging.gatewayapi.com", null, "MyApp")]
    [InlineData("https://messaging.gatewayapi.eu", "Override", "Override")]
    public async Task Send_UsesCurrentSingleMessageApi(string baseUrl, string? from, string sender)
    {
        using var handler = new MockHttpMessageHandler();
        string? scheme = null, token = null, accept = null, mediaType = null, body = null;
        handler.Expect(HttpMethod.Post, baseUrl + "/mobile/single").Respond(async request =>
        {
            scheme = request.Headers.Authorization?.Scheme;
            token = request.Headers.Authorization?.Parameter;
            accept = request.Headers.Accept.ToString();
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Accepted)
            { Content = new StringContent(GatewayApiResponseMapperTests.Accepted) };
        });
        var result = await Create(handler, baseUrl).SendAsync(new SmsMessage
        { To = "+4512345678", Body = "Hello & Καλημέρα 🌍", From = from });
        scheme.Should().Be("Token");
        token.Should().Be("fixture-token");
        accept.Should().Be("application/json");
        mediaType.Should().Be("application/json");
        body.Should().NotBeNull();
        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        root.EnumerateObject().Count().Should().Be(3);
        root.GetProperty("sender").GetString().Should().Be(sender);
        root.GetProperty("message").GetString().Should().Be("Hello & Καλημέρα 🌍");
        root.GetProperty("recipient").GetInt64().Should().Be(4512345678);
        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(202, false, true, null)]
    [InlineData(403, false, false, "403")]
    [InlineData(422, false, false, "422")]
    [InlineData(408, true, true, "408")]
    [InlineData(429, true, true, "429")]
    [InlineData(503, true, true, "503")]
    public async Task Send_UnreadableBodyPreservesHttpClassification(int status, bool transient, bool uncertain, string? code)
    {
        using var handler = new MockHttpMessageHandler();
        handler.When("*").Respond(_ =>
        {
            var content = new StringContent("private");
            content.Headers.ContentType!.CharSet = "invalid-charset";
            return new HttpResponseMessage((HttpStatusCode)status) { Content = content };
        });
        var result = await Create(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(uncertain);
        result.ErrorCode.Should().Be(code);
    }

    [Theory]
    [InlineData("", null)] [InlineData("45123,45678", null)]
    [InlineData("+45bad", null)] [InlineData("00004512345678", null)]
    [InlineData("+9999999999999999", null)] [InlineData("+4512345678", "ab")]
    [InlineData("+4512345678", "NineteenCharacters!")]
    public async Task InvalidMessage_DoesNotReachHttp(string recipient, string? sender)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = recipient, Body = "Hello", From = sender });
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public async Task TransportFailure_ClassifiesAcceptance(bool dns)
    {
        using var handler = new MockHttpMessageHandler();
        handler.When("*").Throw(new HttpRequestException(dns ? HttpRequestError.NameResolutionError : HttpRequestError.ConnectionError));
        var result = await Create(handler).SendAsync(Message());
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().Be(!dns);
    }

    [Fact]
    public async Task Cancellation_IsPropagated()
    {
        using var handler = new MockHttpMessageHandler();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var act = () => Create(handler).SendAsync(Message(), cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Timeout_IsTransientAndUncertain()
    {
        using var handler = new MockHttpMessageHandler();
        handler.When("*").Throw(new TaskCanceledException());
        var result = await Create(handler).SendAsync(Message());
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(null, "MyApp", "https://messaging.gatewayapi.com")]
    [InlineData("Token fixture", "MyApp", "https://messaging.gatewayapi.com")]
    [InlineData("fixture", "ab", "https://messaging.gatewayapi.com")]
    [InlineData("fixture", "MyApp", "https://gatewayapi.com")]
    [InlineData("fixture", "MyApp", "http://messaging.gatewayapi.com")]
    public void Registration_ValidatesOptions(string? token, string sender, string baseUrl)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "gateway");
        var act = () => builder.UseGatewayApi("gateway", o => { o.ApiToken = token; o.From = sender; o.BaseUrl = baseUrl; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesClientAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "gateway";
            o.Providers["gateway"] = new SmsProviderOptions { Type = SmsProviderType.GatewayApi };
        }).UseGatewayApi("gateway", o => { o.ApiToken = "fixture"; o.From = "MyApp"; });
        using var sp = services.BuildServiceProvider();
        sp.GetRequiredService<ISmsClient>().Should().NotBeNull();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.GatewayApi);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.GatewayApi");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Send_OptionalReferenceSupportsWebhookCorrelation()
    {
        using var handler = new MockHttpMessageHandler();
        string? capturedBody = null;
        handler.Expect(HttpMethod.Post, "https://messaging.gatewayapi.com/mobile/single").Respond(async request =>
        {
            capturedBody = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Accepted)
            { Content = new StringContent(GatewayApiResponseMapperTests.Accepted.Replace("null", "\"order-123\"", StringComparison.Ordinal)) };
        });
        var result = await Create(handler).SendAsync(new SmsMessage
        {
            To = "+4512345678", Body = "Hello",
            Metadata = new Dictionary<string, string> { ["GatewayApi.Reference"] = "order-123" }
        });
        result.Success.Should().BeTrue();
        capturedBody.Should().NotBeNull();
        using var json = JsonDocument.Parse(capturedBody!);
        json.RootElement.GetProperty("reference").GetString().Should().Be("order-123");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(39015, true)]
    [InlineData(39016, false)]
    public async Task Send_MessageLengthUsesUnicodeCharacters(int characters, bool accepted)
    {
        using var handler = new MockHttpMessageHandler();
        if (accepted)
            handler.Expect(HttpMethod.Post, "https://messaging.gatewayapi.com/mobile/single")
                .Respond(HttpStatusCode.Accepted, "application/json", GatewayApiResponseMapperTests.Accepted);
        var result = await Create(handler).SendAsync(new SmsMessage
        { To = "+4512345678", Body = string.Concat(Enumerable.Repeat("🌍", characters)) });
        result.Success.Should().Be(accepted);
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(422, """{"detail":[{"input":"fixture-token +4512345678 private body"}]}""", false)]
    [InlineData(429, """{"message":"fixture-token +4512345678 private body"}""", true)]
    public async Task SendAsync_RegisteredClientSuppressesSensitiveLogsAndDoesNotFailOver(
        int httpStatus, string json, bool ambiguous)
    {
        using var primary = new MockHttpMessageHandler();
        using var fallback = new MockHttpMessageHandler();
        primary.Expect(HttpMethod.Post, "https://messaging.gatewayapi.com/mobile/single")
            .Respond((HttpStatusCode)httpStatus, "application/json", json);

        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddSmsBridge(o =>
            {
                o.DefaultProvider = "gateway";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("gateway", new SmsProviderOptions { Type = SmsProviderType.GatewayApi });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseGatewayApi("gateway", o => { o.ApiToken = Key; o.From = "MyApp"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.GatewayApi")
            .ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt")
            .ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<ISmsClient>();
        var result = await client.SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("gateway");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.IsTransientFailure.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        capture.Entries.Should().NotBeEmpty();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(Key);
        logs.Should().NotContain(Uri.EscapeDataString(Key));
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
        logs.Should().Contain("Authorization: *");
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

    [Theory]
    [InlineData(202, false, true)]
    [InlineData(403, false, false)]
    [InlineData(503, true, true)]
    public async Task Send_MalformedJsonPreservesClassification(int httpStatus, bool transient, bool uncertain)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, "https://messaging.gatewayapi.com/mobile/single")
            .Respond((HttpStatusCode)httpStatus, "text/html", "<html>private</html>");
        var result = await Create(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(uncertain);
        result.ErrorMessage.Should().NotContain("private");
        handler.VerifyNoOutstandingExpectation();
    }

    private static SmsMessage Message() => new() { To = "+4512345678", Body = "Hello" };
    private static GatewayApiSmsProvider Create(MockHttpMessageHandler handler, string baseUrl = "https://messaging.gatewayapi.com")
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.GatewayApi").Returns(handler.ToHttpClient());
        return new GatewayApiSmsProvider("gateway", new GatewayApiOptions
        { ApiToken = "fixture-token", From = "MyApp", BaseUrl = baseUrl }, factory);
    }
}
