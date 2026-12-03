using System.Collections.Concurrent;
using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.CmCom;

namespace SmsBridge.ProviderTests;

public sealed class CmComProviderTests
{
    private const string Endpoint = "https://gw.messaging.cm.com/v1.0/message";
    private const string Token = "11111111-2222-3333-4444-555555555555";
    private const string Recipient = "+447911123456";

    [Theory]
    [InlineData(null, "MyApp")]
    [InlineData("Other", "Other")]
    public async Task SendAsync_UsesCurrentHeaderAuthenticationAndSmsOnlyPayload(string? from, string sender)
    {
        string? reference = null;
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            request.Headers.GetValues("X-CM-PRODUCTTOKEN").Should().ContainSingle().Which.Should().Be(Token);
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            var json = JsonNode.Parse(await request.Content.ReadAsStringAsync())!;
            json["messages"]!["authentication"].Should().BeNull();
            var item = json["messages"]!["msg"]![0]!;
            reference = item["reference"]!.GetValue<string>();
            reference.Should().HaveLength(32);
            item["from"]!.GetValue<string>().Should().Be(sender);
            item["to"]![0]!["number"]!.GetValue<string>().Should().Be("00447911123456");
            item["allowedChannels"]![0]!.GetValue<string>().Should().Be("SMS");
            item["body"]!["type"]!.GetValue<string>().Should().Be("auto");
            item["body"]!["content"]!.GetValue<string>().Should().Be("Hello 🌍");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($$"""{"errorCode":0,"messages":[{"to":"00447911123456","status":"Accepted","messageErrorCode":0,"reference":"{{reference}}"}]}""") };
        });
        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = "Hello 🌍", From = from });
        result.Success.Should().BeTrue(); result.ProviderMessageId.Should().Be(reference);
        result.Status.Should().Be(SmsDeliveryStatus.Accepted); handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, "{}", true, false)]
    [InlineData(200, "<html>proxy</html>", true, false)]
    [InlineData(200, "null", true, false)]
    [InlineData(200, """{"errorCode":0,"messages":[]}""", true, false)]
    [InlineData(200, """{"errorCode":201,"messages":[{"to":"00447911123456","status":"Rejected","messageErrorCode":304,"messageDetails":"private-text"}]}""", false, false)]
    [InlineData(400, """{"errorCode":101,"messages":[],"details":"11111111-2222-3333-4444-555555555555"}""", false, false)]
    [InlineData(429, "{}", true, true)]
    [InlineData(503, "{}", true, true)]
    [InlineData(401, "{}", false, false)]
    public async Task SendAsync_HandlesFailuresSafely(int status, string json, bool ambiguous, bool transient)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, "application/json", json);
        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = "private-text" });
        result.Success.Should().BeFalse(); result.MayHaveBeenAccepted.Should().Be(ambiguous); result.IsTransientFailure.Should().Be(transient);
        result.ErrorMessage.Should().NotContain(Token).And.NotContain(Recipient).And.NotContain("private-text");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-guid")]
    [InlineData("11111111222233334444555555555555")]
    public void UseCmCom_RequiresHyphenatedToken(string? token)
    {
        var services = new ServiceCollection();
        var act = () => services.AddSmsBridge(o => o.DefaultProvider = "cmcom").UseCmCom("cmcom", o => { o.ProductToken = token; o.From = "MyApp"; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public async Task SendAsync_InvalidRecipientDoesNotUseHttp()
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = "07911123456", Body = "Hello" });
        result.ErrorCode.Should().Be("invalid_recipient"); result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Fact]
    public void RegisteredHandler_DisablesRedirects()
    {
        var services = new ServiceCollection().AddLogging(); Register(services);
        using var sp = services.BuildServiceProvider();
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.CmCom");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task RegisteredClient_RedactsTokenAndSuppresses429Failover()
    {
        using var primary = new MockHttpMessageHandler(); primary.Expect(HttpMethod.Post, Endpoint).Respond(HttpStatusCode.TooManyRequests, "application/json", "{}");
        using var fallback = new MockHttpMessageHandler(); using var capture = new Capture();
        var services = new ServiceCollection(); services.AddLogging(o => o.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddHttpClient("SmsBridge.CmCom").RedactLoggedHeaders(_ => false);
        Register(services).UseTextbelt("fallback", o => o.ApiKey = "fallback-key");
        services.AddHttpClient("SmsBridge.CmCom").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = "private-text" });
        result.Provider.Should().Be("cmcom"); result.MayHaveBeenAccepted.Should().BeTrue();
        fallback.GetMatchCount(fallback.Fallback).Should().Be(0); primary.VerifyNoOutstandingExpectation();
        var logs = string.Join('\n', capture.Entries); logs.Should().Contain("X-CM-PRODUCTTOKEN: *");
        logs.Should().NotContain(Token).And.NotContain(Recipient).And.NotContain("private-text");
    }

    private static SmsBridgeBuilder Register(IServiceCollection services) => services.AddSmsBridge(o =>
    {
        o.DefaultProvider = "cmcom"; o.EnableFailover = true; o.FailoverProvider = "fallback";
        o.Providers.Add("cmcom", new SmsProviderOptions { Type = SmsProviderType.CmCom });
        o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
    }).UseCmCom("cmcom", o => { o.ProductToken = Token; o.From = "MyApp"; });
    private static CmComSmsProvider Create(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>(); factory.CreateClient("SmsBridge.CmCom").Returns(handler.ToHttpClient());
        return new("cmcom", new CmComOptions { ProductToken = Token, From = "MyApp" }, factory);
    }
    private sealed class Capture : ILoggerProvider
    {
        public ConcurrentQueue<string> Entries { get; } = new();
        public ILogger CreateLogger(string categoryName) => new Logger(Entries); public void Dispose() { }
        private sealed class Logger(ConcurrentQueue<string> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => entries.Enqueue(formatter(state, exception));
        }
    }
}
