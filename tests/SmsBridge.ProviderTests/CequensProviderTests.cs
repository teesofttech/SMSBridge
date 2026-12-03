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

public sealed class CequensProviderTests
{
    private const string Endpoint = "https://apis.cequens.com/sms/v1/messages";
    private const string Token = "cequens-private-token";
    private const string Recipient = "+201234567890";
    private const string Accepted = """{"replyCode":0,"data":{"SentSMSIDs":[{"SMSId":"message-id"}],"InvalidRecipients":""}}""";

    [Theory]
    [InlineData(null, "Hello", "MyApp", "text")]
    [InlineData("Override", "Hello 🌍", "Override", "unicode")]
    public async Task Send_UsesOfficialRequestAndStrictAcceptance(string? from, string body, string sender, string type)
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
                ["senderName"] = sender, ["messageText"] = body,
                ["messageType"] = type, ["recipients"] = Recipient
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
    [InlineData(200, """{"messageId":"old-issue-shape","status":0}""", false, true)]
    [InlineData(200, """{"replyCode":"0","data":{"SentSMSIDs":[{"SMSId":"id"}],"InvalidRecipients":""}}""", false, true)]
    [InlineData(200, """{"replyCode":0,"data":{"SentSMSIDs":[],"InvalidRecipients":""}}""", false, true)]
    [InlineData(200, """{"replyCode":0,"data":{"SentSMSIDs":[{"SMSId":"id"}]}}""", false, true)]
    [InlineData(200, """{"replyCode":0,"data":{"SentSMSIDs":[{"SMSId":17}],"InvalidRecipients":""}}""", false, true)]
    [InlineData(200, """{"replyCode":0,"data":{"SentSMSIDs":[{"SMSId":"id1"},{"SMSId":"id2"}],"InvalidRecipients":""}}""", false, true)]
    [InlineData(200, """{"replyCode":0,"data":{"SentSMSIDs":[{"SMSId":"id"}],"InvalidRecipients":"+201234567890"}}""", false, true)]
    [InlineData(200, """{"replyCode":0,"data":{"SentSMSIDs":[{"SMSId":"id"}],"InvalidRecipients":""},"error":{}}""", false, true)]
    [InlineData(200, """{"replyCode":0,"data":{"SentSMSIDs":[],"InvalidRecipients":"+201234567890"}}""", false, false)]
    [InlineData(400, """{"replyCode":-1,"error":{"internalErrors":[{"code":-12,"details":"cequens-private-token private body"}]}}""", false, false)]
    [InlineData(401, "{}", false, false)]
    [InlineData(400, """{"replyCode":-1,"data":{"SentSMSIDs":[{"SMSId":"id"}]}}""", false, true)]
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
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "cequens");
        var act = () => builder.UseCequens("cequens", o => { o.ApiToken = token; o.From = from; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_DisablesRedirectsOnActualPrimaryHandler()
    {
        using var provider = Services().BuildServiceProvider();
        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(HttpClientNames.Cequens);
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Theory]
    [InlineData(200, Accepted)]
    [InlineData(429, """{"error":"cequens-private-token +201234567890 private body"}""")]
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
        services.AddHttpClient(HttpClientNames.Cequens).RedactLoggedHeaders(_ => false);
        Register(services, true).UseTextbelt("fallback", o => o.ApiKey = "fixture");
        services.AddHttpClient(HttpClientNames.Cequens).ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient(HttpClientNames.Textbelt).ConfigurePrimaryHttpMessageHandler(() => fallback);
        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = "private body" });
        result.Provider.Should().Be("cequens");
        result.Success.Should().Be(status == 200);
        result.MayHaveBeenAccepted.Should().Be(status == 429);
        primary.GetMatchCount(primaryRequest).Should().Be(1);
        fallback.GetMatchCount(fallbackRequest).Should().Be(0);
        fallback.GetMatchCount(fallback.Fallback).Should().Be(0);
        var logs = string.Join('\n', capture.Entries);
        logs.Should().Contain("System.Net.Http.HttpClient.SmsBridge.Cequens");
        logs.Should().Contain("Authorization: *");
        logs.Should().NotContain(Token);
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain("private body");
    }

    private static IServiceCollection Services(MockHttpMessageHandler? handler = null)
    {
        var services = new ServiceCollection().AddLogging();
        Register(services);
        if (handler is not null) services.AddHttpClient(HttpClientNames.Cequens).ConfigurePrimaryHttpMessageHandler(() => handler);
        return services;
    }

    private static SmsBridgeBuilder Register(IServiceCollection services, bool failover = false) =>
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "cequens";
            o.EnableFailover = failover;
            o.FailoverProvider = failover ? "fallback" : null;
            o.Providers.Add("cequens", new SmsProviderOptions { Type = SmsProviderType.Cequens });
            if (failover) o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
        }).UseCequens("cequens", o => { o.ApiToken = Token; o.From = "MyApp"; });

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
