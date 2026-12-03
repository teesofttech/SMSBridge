using System.Collections.Concurrent;
using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.ProviderTests;

public sealed class D7NetworksProviderTests
{
    private const string Endpoint = "https://api.d7networks.com/messages/v1/send";
    private const string Token = "d7networks-private-token";
    private const string Recipient = "+201234567890";
    private const string Accepted = """{"request_id":"message-id","status":"accepted","created_at":"2001-08-05T12:52:38.393Z"}""";

    [Theory]
    [InlineData(null, "Hello", "MyApp" )]
    [InlineData("Override", "Hello 🌍", "Override" )]
    public async Task Send_UsesOfficialRequestAndStrictAcceptance(string? from, string body, string sender)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            request.Headers.Authorization!.Scheme.Should().Be("Bearer");
            request.Headers.Authorization.Parameter.Should().Be(Token);
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            request.Headers.Accept.ToString().Should().Be("application/json");
            var actual = JsonNode.Parse(await request.Content.ReadAsStringAsync());
            var expected = new JsonObject
            {
                ["messages"] = new JsonArray(new JsonObject
                {
                    ["channel"] = "sms", ["recipients"] = new JsonArray(JsonValue.Create(Recipient)),
                    ["content"] = body, ["msg_type"] = "text", ["data_coding"] = "auto"
                }),
                ["message_globals"] = new JsonObject { ["originator"] = sender }
            };
            JsonNode.DeepEquals(actual, expected).Should().BeTrue();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Accepted) };
        });
        using var services = Services(handler).BuildServiceProvider();
        var result = await services.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage
        {
            To = Recipient, Body = body, From = from
        });
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("message-id");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, "{}", false, true)]
    [InlineData(200, "not json", false, true)]
    [InlineData(200, "[]", false, true)]
    [InlineData(200, "null", false, true)]
    [InlineData(200, """{"request_id":"id","status":"pending"}""", false, true)]
    [InlineData(200, """{"request_id":12,"status":"accepted"}""", false, true)]
    [InlineData(200, """{"request_id":" ","status":"accepted"}""", false, true)]
    [InlineData(200, """{"status":"accepted"}""", false, true)]
    [InlineData(200, """{"request_id":"id","status":"accepted","detail":{}}""", false, true)]
    [InlineData(200, """{"request_id":"id","status":"accepted","error":{}}""", false, true)]
    [InlineData(200, """{"request_id":"id","status":"rejected"}""", false, false)]
    [InlineData(400, """{"detail":{"message":"d7networks-private-token private body"}}""", false, false)]
    [InlineData(401, "{}", false, false)]
    [InlineData(402, "{}", false, false)]
    [InlineData(403, "{}", false, false)]
    [InlineData(404, "{}", false, false)]
    [InlineData(422, "{}", false, false)]
    [InlineData(400, """{"request_id":"id","status":"accepted"}""", false, true)]
    [InlineData(429, "{}", true, true)]
    [InlineData(429, "<html>proxy</html>", true, true)]
    [InlineData(408, "{}", true, true)]
    [InlineData(503, "{}", true, true)]
    public async Task Send_MapsRejectionAndAmbiguousOutcomes(int status, string body, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, "application/json", body);
        using var provider = Services(handler).BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = "private body" });
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain(Token);
        result.ErrorMessage.Should().NotContain(Recipient);
        result.ErrorMessage.Should().NotContain("private body");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("+201234567890,+201111111111", "Hello")]
    [InlineData("201234567890", "Hello")]
    [InlineData("+201234567890", " ")]
    public async Task Send_RejectsInvalidInputWithoutHttp(string recipient, string body)
    {
        using var handler = new MockHttpMessageHandler();
        using var provider = Services(handler).BuildServiceProvider();
        var result = await provider.GetServices<ISmsProvider>().Single()
            .SendAsync(new SmsMessage { To = recipient, Body = body });
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        handler.GetMatchCount(handler.Fallback).Should().Be(0);
    }

    [Theory]
    [InlineData(null, "MyApp")]
    [InlineData("bad token", "MyApp")]
    [InlineData("token\n", "MyApp")]
    [InlineData("token", " ")]
    [InlineData("token", "bad\nsender")]
    public void Registration_RejectsInvalidConfiguration(string? token, string? from)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "d7networks");
        var act = () => builder.UseD7Networks("d7networks", o => { o.ApiToken = token; o.From = from; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_DisablesRedirectsOnActualPrimaryHandler()
    {
        using var provider = Services().BuildServiceProvider();
        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(HttpClientNames.D7Networks);
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Theory]
    [InlineData(200, Accepted)]
    [InlineData(429, """{"error":"d7networks-private-token +201234567890 private body"}""")]
    public async Task RegisteredClient_RedactsCredentialsAndNeverFailsOverOn429(int status, string body)
    {
        using var capture = new CapturingLoggerProvider();
        using var primary = new MockHttpMessageHandler();
        var primaryRequest = primary.When(HttpMethod.Post, Endpoint).Respond(request =>
        {
            request.Headers.Authorization!.Parameter.Should().Be(Token);
            return new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) };
        });
        using var fallback = new MockHttpMessageHandler();
        var fallbackRequest = fallback.When("https://textbelt.com/text")
            .Respond("application/json", """{"success":true,"textId":"fallback"}""");
        var services = new ServiceCollection();
        services.AddLogging(o => o.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddHttpClient(HttpClientNames.D7Networks).RedactLoggedHeaders(_ => false);
        Register(services, true).UseTextbelt("fallback", o => o.ApiKey = "fixture");
        services.AddHttpClient(HttpClientNames.D7Networks).ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient(HttpClientNames.Textbelt).ConfigurePrimaryHttpMessageHandler(() => fallback);
        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = "private body" });
        result.Provider.Should().Be("d7networks");
        result.Success.Should().Be(status == 200);
        result.MayHaveBeenAccepted.Should().Be(status == 429);
        primary.GetMatchCount(primaryRequest).Should().Be(1);
        fallback.GetMatchCount(fallbackRequest).Should().Be(0);
        fallback.GetMatchCount(fallback.Fallback).Should().Be(0);
        var logs = string.Join('\n', capture.Entries);
        logs.Should().Contain("System.Net.Http.HttpClient.SmsBridge.D7Networks");
        logs.Should().Contain("Authorization: *");
        logs.Should().NotContain(Token);
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain("private body");
    }

    private static IServiceCollection Services(MockHttpMessageHandler? handler = null)
    {
        var services = new ServiceCollection().AddLogging();
        Register(services);
        if (handler is not null) services.AddHttpClient(HttpClientNames.D7Networks).ConfigurePrimaryHttpMessageHandler(() => handler);
        return services;
    }

    private static SmsBridgeBuilder Register(IServiceCollection services, bool failover = false) =>
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "d7networks";
            o.EnableFailover = failover;
            o.FailoverProvider = failover ? "fallback" : null;
            o.Providers.Add("d7networks", new SmsProviderOptions { Type = SmsProviderType.D7Networks });
            if (failover) o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
        }).UseD7Networks("d7networks", o => { o.ApiToken = Token; o.From = "MyApp"; });

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Entries { get; } = new();
        public ILogger CreateLogger(string category) => new CapturingLogger(category, Entries);
        public void Dispose() { }
        private sealed class CapturingLogger(string category, ConcurrentQueue<string> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel level) => true;
            public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error,
                Func<TState, Exception?, string> formatter) => entries.Enqueue(category + ": " + formatter(state, error));
        }
    }
}
