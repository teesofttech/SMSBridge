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
using SmsBridge.Providers.Advanta;

namespace SmsBridge.ProviderTests;

public sealed class AdvantaProviderTests
{
    private const string Endpoint = "https://quicksms.advantasms.com/api/services/sendsms";
    private const string ApiKey = "test-api-key";
    private const string PartnerId = "1234";
    private const string Recipient = "+254700000000";
    private const string MessageBody = "Hello from SMSBridge";

    [Theory]
    [InlineData(null, "ADVANTA")]
    [InlineData("Override", "Override")]
    public async Task Send_PostsTheDocumentedJsonBody(string? from, string shortcode)
    {
        using var handler = new MockHttpMessageHandler();
        string? mediaType = null, body = null;
        var hasAuthorization = true;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            hasAuthorization = request.Headers.Authorization is not null;
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(AdvantaResponseMapperTests.Success) };
        });

        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = from });

        mediaType.Should().Be("application/json");
        hasAuthorization.Should().BeFalse();
        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("apikey", "partnerID", "message", "shortcode", "mobile");
        root.GetProperty("apikey").GetString().Should().Be(ApiKey);
        root.GetProperty("partnerID").GetString().Should().Be(PartnerId);
        root.GetProperty("message").GetString().Should().Be(MessageBody);
        root.GetProperty("shortcode").GetString().Should().Be(shortcode);
        root.GetProperty("mobile").GetString().Should().Be("254700000000");
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("1234567890");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("254700000000", "254700000000")]
    [InlineData("0700000000", "0700000000")]
    public async Task Send_AcceptsTheDocumentedNumberFormats(string to, string mobile)
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(AdvantaResponseMapperTests.Success) };
        });
        (await Create(handler).SendAsync(new SmsMessage { To = to, Body = "Hi" })).Success.Should().BeTrue();
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("mobile").GetString().Should().Be(mobile);
    }

    [Theory]
    [InlineData("254700000000,254711111111", null, "Hi", "invalid_recipient")]
    [InlineData("+254 700000000", null, "Hi", "invalid_recipient")]
    [InlineData("12345678", null, "Hi", "invalid_recipient")]
    [InlineData(Recipient, " ", "Hi", null)]
    [InlineData(Recipient, "Bad\nSender", "Hi", "invalid_sender")]
    [InlineData(Recipient, null, " ", "invalid_message")]
    public async Task Send_RejectsInvalidInputLocally(string to, string? from, string body, string? code)
    {
        using var handler = new MockHttpMessageHandler();
        var send = handler.When(HttpMethod.Post, Endpoint);
        send.Respond("application/json", AdvantaResponseMapperTests.Success);
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        if (code is null)
        {
            // A blank From falls back to the configured shortcode.
            result.Success.Should().BeTrue();
            return;
        }
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
        handler.GetMatchCount(send).Should().Be(0);
    }

    [Theory]
    [InlineData(null, PartnerId, "ADVANTA")]
    [InlineData("key with space", PartnerId, "ADVANTA")]
    [InlineData(ApiKey, null, "ADVANTA")]
    [InlineData(ApiKey, "12 34", "ADVANTA")]
    [InlineData(ApiKey, PartnerId, null)]
    [InlineData(ApiKey, PartnerId, " ADVANTA")]
    public void Registration_RejectsInvalidSettings(string? key, string? partnerId, string? shortcode)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "advanta");
        var act = () => builder.UseAdvanta("advanta", o => { o.ApiKey = key; o.PartnerId = partnerId; o.Shortcode = shortcode; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "advanta";
            o.Providers["advanta"] = new SmsProviderOptions { Type = SmsProviderType.Advanta };
        }).UseAdvanta("advanta", o => { o.ApiKey = ApiKey; o.PartnerId = PartnerId; o.Shortcode = "ADVANTA"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.Advanta);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.Advanta");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationSendsCredentialsInTheBody()
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(AdvantaResponseMapperTests.Success) };
        });
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "advanta",
            ["SmsBridge:Providers:advanta:Type"] = "Advanta",
            ["SmsBridge:Providers:advanta:ApiKey"] = ApiKey,
            ["SmsBridge:Providers:advanta:PartnerId"] = PartnerId,
            ["SmsBridge:Providers:advanta:Shortcode"] = "CONFIG"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.Advanta").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();

        (await sp.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = "Hi" })).Success.Should().BeTrue();
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("partnerID").GetString().Should().Be(PartnerId);
        json.RootElement.GetProperty("shortcode").GetString().Should().Be("CONFIG");
    }

    [Theory]
    [InlineData(200, """{"responses":[{"response-code":1003,"response-description":"private body","mobile":"254700000000"}]}""", false)]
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
                o.DefaultProvider = "advanta";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("advanta", new SmsProviderOptions { Type = SmsProviderType.Advanta });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseAdvanta("advanta", o => { o.ApiKey = ApiKey; o.PartnerId = PartnerId; o.Shortcode = "ADVANTA"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.Advanta").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("advanta");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(ApiKey);
        logs.Should().NotContain("254700000000");
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
    }

    private static AdvantaSmsProvider Create(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Advanta").Returns(_ => handler.ToHttpClient());
        return new AdvantaSmsProvider("advanta",
            new AdvantaOptions { ApiKey = ApiKey, PartnerId = PartnerId, Shortcode = "ADVANTA" }, factory);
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
