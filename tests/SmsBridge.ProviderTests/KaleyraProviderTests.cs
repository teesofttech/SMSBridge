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
using SmsBridge.Providers.Kaleyra;

namespace SmsBridge.ProviderTests;

public sealed class KaleyraProviderTests
{
    private const string Recipient = "+447911123456";
    private const string Key = "kaleyra-private-key-fixture";
    private const string Accepted = """{"id":"batch-id","totalCount":1,"data":[{"message_id":"batch-id:1","recipient":"+447911123456"}],"error":{}}""";

    [Theory]
    [InlineData(KaleyraRegion.India, "api.in.kaleyra.io", "MKT")]
    [InlineData(KaleyraRegion.Singapore, "api.ap.kaleyra.io", "DEFAULT")]
    [InlineData(KaleyraRegion.Europe, "api.eu.kaleyra.io", "DEFAULT")]
    [InlineData(KaleyraRegion.NorthAmerica, "api.na.kaleyra.io", "OTP")]
    public async Task SendAsync_UsesDocumentedRegionAndJson(KaleyraRegion region, string host, string type)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, $"https://{host}/v1/HXfixture/sms").Respond(async request =>
        {
            request.Headers.GetValues("api-key").Should().ContainSingle().Which.Should().Be(Key);
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            var json = JsonNode.Parse(await request.Content.ReadAsStringAsync())!;
            json["to"]!.GetValue<string>().Should().Be(Recipient);
            json["sender"]!.GetValue<string>().Should().Be("Override");
            json["body"]!.GetValue<string>().Should().Be("Hello 🌍");
            json["type"]!.GetValue<string>().Should().Be(type);
            json["unicode"]!.GetValue<string>().Should().Be("AUTO");
            json["callback_profile_id"]!.GetValue<string>().Should().Be("profile-fixture");
            if (region == KaleyraRegion.India) json["template_id"]!.GetValue<string>().Should().Be("123456789012");
            else json["template_id"].Should().BeNull();
            json["time"].Should().BeNull(); json["flash"].Should().BeNull();
            return new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent(Accepted) };
        });
        var result = await Create(handler, region, type).SendAsync(new SmsMessage { To = Recipient, Body = "Hello 🌍", From = "Override" });
        result.Success.Should().BeTrue(); result.ProviderMessageId.Should().Be("batch-id:1");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted); handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, "{}", true, false)]
    [InlineData(202, "null", true, false)]
    [InlineData(200, "<html>proxy</html>", true, false)]
    [InlineData(200, """{"code":"E401","data":[],"error":{"body":"private-text"}}""", false, false)]
    [InlineData(400, """{"code":"E418","data":[],"message":"kaleyra-private-key-fixture"}""", false, false)]
    [InlineData(200, """{"code":"E9999","data":[]}""", true, false)]
    [InlineData(200, """{"id":"batch-id","totalCount":1,"data":[],"error":{}}""", true, false)]
    [InlineData(429, "{}", true, true)]
    [InlineData(429, "<html>proxy</html>", true, true)]
    [InlineData(503, "{}", true, true)]
    [InlineData(408, "{}", true, true)]
    public async Task SendAsync_HandlesRejectedOrAmbiguousResults(int status, string json, bool ambiguous, bool transient)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, "https://api.eu.kaleyra.io/v1/HXfixture/sms").Respond((HttpStatusCode)status, "application/json", json);
        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = "private-text" });
        result.Success.Should().BeFalse(); result.MayHaveBeenAccepted.Should().Be(ambiguous); result.IsTransientFailure.Should().Be(transient);
        result.ErrorMessage.Should().NotContain(Key).And.NotContain(Recipient).And.NotContain("private-text"); handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(4000, true)]
    [InlineData(4001, false)]
    public async Task SendAsync_EnforcesDocumentedTextBoundary(int length, bool accepted)
    {
        using var handler = new MockHttpMessageHandler();
        if (accepted) handler.Expect(HttpMethod.Post, "https://api.eu.kaleyra.io/v1/HXfixture/sms").Respond("application/json", Accepted);
        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = new string('a', length) });
        result.Success.Should().Be(accepted); handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(null, "DEFAULT", null)]
    [InlineData(KaleyraRegion.Europe, "SMS", null)]
    [InlineData(KaleyraRegion.India, "DEFAULT", "123456789012")]
    [InlineData(KaleyraRegion.India, "TXN", null)]
    [InlineData((KaleyraRegion)99, "OTP", null)]
    public void UseKaleyra_RejectsUnsupportedConfiguration(KaleyraRegion? region, string type, string? template)
    {
        var services = new ServiceCollection();
        var act = () => services.AddSmsBridge(o => o.DefaultProvider = "kaleyra").UseKaleyra("kaleyra", o =>
        { Configure(o); o.Region = region; o.MessageType = type; o.TemplateId = template; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void RegisteredHandler_DisablesRedirects()
    {
        var services = new ServiceCollection().AddLogging(); Register(services);
        using var sp = services.BuildServiceProvider();
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.Kaleyra");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task RegisteredClient_RedactsApiKeyAndDoesNotFailOverOn429()
    {
        using var primary = new MockHttpMessageHandler(); primary.Expect(HttpMethod.Post, "https://api.eu.kaleyra.io/v1/HXfixture/sms").Respond(HttpStatusCode.TooManyRequests, "application/json", "{}");
        using var fallback = new MockHttpMessageHandler(); using var capture = new Capture();
        var services = new ServiceCollection(); services.AddLogging(o => o.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddHttpClient("SmsBridge.Kaleyra").RedactLoggedHeaders(_ => false);
        Register(services).UseTextbelt("fallback", o => o.ApiKey = "fallback-key");
        services.AddHttpClient("SmsBridge.Kaleyra").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = "private-text" });
        result.Provider.Should().Be("kaleyra"); result.MayHaveBeenAccepted.Should().BeTrue(); result.IsTransientFailure.Should().BeTrue();
        fallback.GetMatchCount(fallback.Fallback).Should().Be(0); primary.VerifyNoOutstandingExpectation();
        var logs = string.Join('\n', capture.Entries); logs.Should().Contain("api-key: *");
        logs.Should().NotContain(Key).And.NotContain(Recipient).And.NotContain("private-text");
    }

    private static SmsBridgeBuilder Register(IServiceCollection services) => services.AddSmsBridge(o =>
    {
        o.DefaultProvider = "kaleyra"; o.EnableFailover = true; o.FailoverProvider = "fallback";
        o.Providers.Add("kaleyra", new SmsProviderOptions { Type = SmsProviderType.Kaleyra });
        o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
    }).UseKaleyra("kaleyra", Configure);
    private static void Configure(KaleyraProviderConfig o)
    { o.Sid = "HXfixture"; o.ApiKey = Key; o.From = "MyApp"; o.Region = KaleyraRegion.Europe; o.MessageType = "DEFAULT"; o.CallbackProfileId = "profile-fixture"; }
    private static KaleyraSmsProvider Create(MockHttpMessageHandler handler, KaleyraRegion region = KaleyraRegion.Europe, string type = "DEFAULT")
    {
        var factory = Substitute.For<IHttpClientFactory>(); factory.CreateClient("SmsBridge.Kaleyra").Returns(handler.ToHttpClient());
        return new("kaleyra", new KaleyraOptions { Sid = "HXfixture", ApiKey = Key, From = "MyApp", Region = region, MessageType = type,
            CallbackProfileId = "profile-fixture", TemplateId = region == KaleyraRegion.India ? "123456789012" : null }, factory);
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
