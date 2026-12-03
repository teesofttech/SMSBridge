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

public sealed class Msg91ProviderTests
{
    private const string Endpoint = "https://control.msg91.com/api/v5/flow";
    private const string Token = "msg91-private-token";
    private const string Recipient = "+201234567890";
    private const string Accepted = """{"type":"success","message":"message-id"}""";

    [Theory]
    [InlineData("Hello", "reference")]
    [InlineData("Hello 🌍", "VAR1")]
    public async Task Send_UsesOfficialRequestAndStrictAcceptance(string body, string variable)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            request.Headers.GetValues("authkey").Should().ContainSingle().Which.Should().Be(Token);
            request.Headers.Authorization.Should().BeNull();
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            request.Headers.Accept.ToString().Should().Be("application/json");
            var actual = JsonNode.Parse(await request.Content.ReadAsStringAsync());
            var expected = new JsonObject
            {
                ["template_id"] = "template-fixture",
                ["recipients"] = new JsonArray(new JsonObject
                {
                    ["mobiles"] = Recipient[1..], [variable] = body
                })
            };
            JsonNode.DeepEquals(actual, expected).Should().BeTrue();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Accepted) };
        });
        var collection = new ServiceCollection().AddLogging();
        collection.AddSmsBridge(o =>
        {
            o.DefaultProvider = "msg91";
            o.Providers.Add("msg91", new SmsProviderOptions { Type = SmsProviderType.Msg91 });
        }).UseMsg91("msg91", o => { o.AuthKey = Token; o.TemplateId = "template-fixture"; o.BodyVariable = variable; });
        collection.AddHttpClient(HttpClientNames.Msg91).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var services = collection.BuildServiceProvider();
        var result = await services.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage
        {
            To = Recipient, Body = body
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
    [InlineData(200, """{"type":"success","request_id":"wrong-otp-contract"}""", false, true)]
    [InlineData(200, """{"type":"success","message":12}""", false, true)]
    [InlineData(200, """{"type":"success","message":" "}""", false, true)]
    [InlineData(200, """{"type":"Success","message":"id"}""", false, true)]
    [InlineData(200, """{"type":"success","message":"id","error":{}}""", false, true)]
    [InlineData(200, """{"type":"success","message":"id","errors":[]}""", false, true)]
    [InlineData(200, """{"type":"error","message":"msg91-private-token private body"}""", false, true)]
    [InlineData(400, """{"message":"msg91-private-token private body"}""", false, false)]
    [InlineData(401, "{}", false, false)]
    [InlineData(403, "{}", false, false)]
    [InlineData(422, "{}", false, false)]
    [InlineData(400, """{"type":"success","message":"id"}""", false, true)]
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
    [InlineData(null, "template", "VAR1")]
    [InlineData("key\n", "template", "VAR1")]
    [InlineData("key", " ", "VAR1")]
    [InlineData("key", "template", null)]
    [InlineData("key", "template", "mobiles")]
    [InlineData("key", "template", "bad variable")]
    [InlineData("key", "template", "1VAR")]
    public void Registration_RejectsInvalidConfiguration(string? key, string? template, string? variable)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "msg91");
        var act = () => builder.UseMsg91("msg91", o =>
        {
            o.AuthKey = key; o.TemplateId = template; o.BodyVariable = variable;
        });
        act.Should().Throw<SmsBridgeException>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Send_RejectsUnsupportedSenderAndMetadataWithoutHttp(bool sender)
    {
        using var handler = new MockHttpMessageHandler();
        using var provider = Services(handler).BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage
        {
            To = Recipient, Body = "value", From = sender ? "Override" : null,
            Metadata = sender ? null : new Dictionary<string, string> { ["VAR2"] = "value2" }
        });
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        handler.GetMatchCount(handler.Fallback).Should().Be(0);
    }

    [Fact]
    public void Registration_DisablesRedirectsOnActualPrimaryHandler()
    {
        using var provider = Services().BuildServiceProvider();
        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(HttpClientNames.Msg91);
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Theory]
    [InlineData(200, Accepted)]
    [InlineData(429, """{"error":"msg91-private-token +201234567890 private body"}""")]
    public async Task RegisteredClient_RedactsCredentialsAndNeverFailsOverOn429(int status, string body)
    {
        using var capture = new CapturingLoggerProvider();
        using var primary = new MockHttpMessageHandler();
        var primaryRequest = primary.When(HttpMethod.Post, Endpoint).Respond(request =>
        {
            request.Headers.GetValues("authkey").Should().ContainSingle().Which.Should().Be(Token);
            return new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) };
        });
        using var fallback = new MockHttpMessageHandler();
        var fallbackRequest = fallback.When("https://textbelt.com/text")
            .Respond("application/json", """{"success":true,"textId":"fallback"}""");
        var services = new ServiceCollection();
        services.AddLogging(o => o.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddHttpClient(HttpClientNames.Msg91).RedactLoggedHeaders(_ => false);
        Register(services, true).UseTextbelt("fallback", o => o.ApiKey = "fixture");
        services.AddHttpClient(HttpClientNames.Msg91).ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient(HttpClientNames.Textbelt).ConfigurePrimaryHttpMessageHandler(() => fallback);
        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = "private body" });
        result.Provider.Should().Be("msg91");
        result.Success.Should().Be(status == 200);
        result.MayHaveBeenAccepted.Should().Be(status == 429);
        primary.GetMatchCount(primaryRequest).Should().Be(1);
        fallback.GetMatchCount(fallbackRequest).Should().Be(0);
        fallback.GetMatchCount(fallback.Fallback).Should().Be(0);
        var logs = string.Join('\n', capture.Entries);
        logs.Should().Contain("System.Net.Http.HttpClient.SmsBridge.Msg91");
        logs.Should().Contain("authkey: *");
        logs.Should().NotContain(Token);
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain("private body");
    }

    private static IServiceCollection Services(MockHttpMessageHandler? handler = null)
    {
        var services = new ServiceCollection().AddLogging();
        Register(services);
        if (handler is not null) services.AddHttpClient(HttpClientNames.Msg91).ConfigurePrimaryHttpMessageHandler(() => handler);
        return services;
    }

    private static SmsBridgeBuilder Register(IServiceCollection services, bool failover = false) =>
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "msg91";
            o.EnableFailover = failover;
            o.FailoverProvider = failover ? "fallback" : null;
            o.Providers.Add("msg91", new SmsProviderOptions { Type = SmsProviderType.Msg91 });
            if (failover) o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
        }).UseMsg91("msg91", o => { o.AuthKey = Token; o.TemplateId = "template-fixture"; o.BodyVariable = "reference"; });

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
