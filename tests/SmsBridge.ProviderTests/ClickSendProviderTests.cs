using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.ClickSend;

namespace SmsBridge.ProviderTests;

public sealed class ClickSendProviderTests
{
    private const string Endpoint = "https://rest.clicksend.com/v3/sms/send";
    private const string Recipient = "+61411111111";
    private const string Accepted = """{"response_code":"SUCCESS","data":{"messages":[{"to":"+61411111111","message_id":"message-123","status":"SUCCESS"}]}}""";

    [Theory]
    [InlineData(null, "MyApp")]
    [InlineData("Override", "Override")]
    public async Task SendAsync_UsesOfficialContract(string? from, string sender)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            Encoding.UTF8.GetString(Convert.FromBase64String(request.Headers.Authorization!.Parameter!)).Should().Be("fixture-user:fixture-key");
            request.Headers.Authorization.Scheme.Should().Be("Basic");
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            var json = JsonNode.Parse(await request.Content.ReadAsStringAsync());
            JsonNode.DeepEquals(json, JsonNode.Parse($$"""{"messages":[{"source":"sdk","from":"{{sender}}","body":"Hello 🌍","to":"{{Recipient}}"}]}""")).Should().BeTrue();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Accepted) };
        });
        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = "Hello 🌍", From = from });
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("message-123");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, "{}", false, true)]
    [InlineData(200, "null", false, true)]
    [InlineData(200, "<html>proxy</html>", false, true)]
    [InlineData(200, """{"response_code":"SUCCESS","data":{"messages":[]}}""", false, true)]
    [InlineData(200, """{"response_code":"SUCCESS","data":{"messages":[{"to":"+61411111111","status":"SUCCESS"}]}}""", false, true)]
    [InlineData(200, """{"response_code":"SUCCESS","data":{"messages":[{"to":"+61411111111","status":"INVALID_RECIPIENT"}]}}""", false, false)]
    [InlineData(200, """{"response_code":"INVALID_CREDENTIALS","response_msg":"fixture-key private-text"}""", false, false)]
    [InlineData(200, """{"response_code":"THROTTLED"}""", true, true)]
    [InlineData(200, """{"response_code":"UNKNOWN_FUTURE_CODE"}""", false, true)]
    [InlineData(429, "{}", true, true)]
    [InlineData(429, "<html>proxy</html>", true, true)]
    [InlineData(503, "{}", true, true)]
    [InlineData(408, "{}", true, true)]
    [InlineData(401, "{}", false, false)]
    public async Task SendAsync_MapsRejectedAndAmbiguousResponses(int status, string body, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, "application/json", body);
        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = "private-text" });
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("fixture-key").And.NotContain("private-text").And.NotContain(Recipient);
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("555", "Hi")]
    [InlineData(Recipient, " ")]
    public async Task SendAsync_RejectsInvalidInputWithoutHttp(string to, string body)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body });
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        handler.GetMatchCount(handler.Fallback).Should().Be(0);
    }

    [Theory]
    [InlineData(null, "key", "MyApp")]
    [InlineData("user:name", "key", "MyApp")]
    [InlineData("user", null, "MyApp")]
    [InlineData("user", "key\r\n", "MyApp")]
    [InlineData("user", "key", null)]
    public void UseClickSend_RejectsInvalidConfiguration(string? username, string? key, string? sender)
    {
        var services = new ServiceCollection();
        var act = () => services.AddSmsBridge(o => o.DefaultProvider = "clicksend").UseClickSend("clicksend", o =>
        { o.Username = username; o.ApiKey = key; o.From = sender; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void RegisteredHandler_DisablesRedirects()
    {
        var services = new ServiceCollection().AddLogging(); Register(services);
        using var sp = services.BuildServiceProvider();
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.ClickSend");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task RegisteredClient_RedactsCredentialsAndSuppresses429Failover()
    {
        using var primary = new MockHttpMessageHandler();
        primary.Expect(HttpMethod.Post, Endpoint).Respond(request =>
        {
            request.Headers.Authorization!.Scheme.Should().Be("Basic");
            return new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = new StringContent("{}") };
        });
        using var fallback = new MockHttpMessageHandler();
        using var capture = new Capture();
        var services = new ServiceCollection();
        services.AddLogging(o => o.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddHttpClient("SmsBridge.ClickSend").RedactLoggedHeaders(_ => false);
        Register(services).UseTextbelt("fallback", o => o.ApiKey = "fallback-key");
        services.AddHttpClient("SmsBridge.ClickSend").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = "private-text" });
        result.Provider.Should().Be("clicksend");
        result.MayHaveBeenAccepted.Should().BeTrue();
        result.IsTransientFailure.Should().BeTrue();
        fallback.GetMatchCount(fallback.Fallback).Should().Be(0);
        primary.VerifyNoOutstandingExpectation();
        var logs = string.Join('\n', capture.Entries);
        logs.Should().Contain("Authorization: *");
        logs.Should().NotContain("fixture-user").And.NotContain("fixture-key").And.NotContain(Recipient).And.NotContain("private-text");
        logs.Should().NotContain(Convert.ToBase64String(Encoding.UTF8.GetBytes("fixture-user:fixture-key")));
    }

    private static SmsBridgeBuilder Register(IServiceCollection services) => services.AddSmsBridge(o =>
    {
        o.DefaultProvider = "clicksend"; o.EnableFailover = true; o.FailoverProvider = "fallback";
        o.Providers.Add("clicksend", new SmsProviderOptions { Type = SmsProviderType.ClickSend });
        o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
    }).UseClickSend("clicksend", o => { o.Username = "fixture-user"; o.ApiKey = "fixture-key"; o.From = "MyApp"; });
    private static ClickSendSmsProvider Create(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>(); factory.CreateClient("SmsBridge.ClickSend").Returns(handler.ToHttpClient());
        return new("clicksend", new ClickSendOptions { Username = "fixture-user", ApiKey = "fixture-key", From = "MyApp" }, factory);
    }
    private sealed class Capture : ILoggerProvider
    {
        public ConcurrentQueue<string> Entries { get; } = new();
        public ILogger CreateLogger(string categoryName) => new Logger(Entries);
        public void Dispose() { }
        private sealed class Logger(ConcurrentQueue<string> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => entries.Enqueue(formatter(state, exception));
        }
    }
}
