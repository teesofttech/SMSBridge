using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.SmsLeopard;

namespace SmsBridge.ProviderTests;

public sealed class SmsLeopardProviderTests
{
    private const string Endpoint = "https://api.smsleopard.com/v1/sms/send";
    private const string ApiKey = "test-api-key";
    private const string ApiSecret = "test-api-secret";
    private const string Recipient = "+254700000001";
    private const string MessageBody = "Hello from SMSBridge 🌍";

    [Theory]
    [InlineData(null, "MyBrand")]
    [InlineData("Override", "Override")]
    public async Task Send_PostsTheDocumentedJsonWithBasicAuth(string? from, string source)
    {
        using var handler = new MockHttpMessageHandler();
        string? scheme = null, parameter = null, mediaType = null, body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            scheme = request.Headers.Authorization?.Scheme;
            parameter = request.Headers.Authorization?.Parameter;
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent(SmsLeopardResponseMapperTests.Queued) };
        });

        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = from });

        scheme.Should().Be("Basic");
        parameter.Should().Be(Convert.ToBase64String(Encoding.UTF8.GetBytes($"{ApiKey}:{ApiSecret}")));
        mediaType.Should().Be("application/json");
        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("source", "message", "destination");
        root.GetProperty("source").GetString().Should().Be(source);
        root.GetProperty("message").GetString().Should().Be(MessageBody);
        var destination = root.GetProperty("destination");
        destination.GetArrayLength().Should().Be(1);
        destination[0].EnumerateObject().Select(p => p.Name).Should().Equal("number");
        destination[0].GetProperty("number").GetString().Should().Be("254700000001");
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("eb4647b2-2695-4aba-958e-0b39d965f6d0");
        result.Status.Should().Be(SmsDeliveryStatus.Queued);
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("254700000001,254700000002", null, "Hi", "invalid_recipient")]
    [InlineData("+254 700000001", null, "Hi", "invalid_recipient")]
    [InlineData("12345678", null, "Hi", "invalid_recipient")]
    [InlineData(Recipient, "Bad\nSender", "Hi", "invalid_sender")]
    [InlineData(Recipient, null, " ", "invalid_message")]
    public async Task Send_RejectsInvalidInputLocally(string to, string? from, string body, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var send = handler.When(HttpMethod.Post, Endpoint);
        send.Respond("application/json", SmsLeopardResponseMapperTests.Queued);
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
        handler.GetMatchCount(send).Should().Be(0);
    }

    [Theory]
    [InlineData(null, ApiSecret, "MyBrand")]
    [InlineData("key with space", ApiSecret, "MyBrand")]
    [InlineData("key:colon", ApiSecret, "MyBrand")]
    [InlineData(ApiKey, null, "MyBrand")]
    [InlineData(ApiKey, "secret with space", "MyBrand")]
    [InlineData(ApiKey, ApiSecret, null)]
    [InlineData(ApiKey, ApiSecret, " MyBrand")]
    public void Registration_RejectsInvalidSettings(string? key, string? secret, string? source)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "smsleopard");
        var act = () => builder.UseSmsLeopard("smsleopard", o => { o.ApiKey = key; o.ApiSecret = secret; o.Source = source; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "smsleopard";
            o.Providers["smsleopard"] = new SmsProviderOptions { Type = SmsProviderType.SmsLeopard };
        }).UseSmsLeopard("smsleopard", o => { o.ApiKey = ApiKey; o.ApiSecret = ApiSecret; o.Source = "MyBrand"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.SmsLeopard);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.SmsLeopard");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationSendsTheSource()
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent(SmsLeopardResponseMapperTests.Queued) };
        });
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "smsleopard",
            ["SmsBridge:Providers:smsleopard:Type"] = "SmsLeopard",
            ["SmsBridge:Providers:smsleopard:ApiKey"] = ApiKey,
            ["SmsBridge:Providers:smsleopard:ApiSecret"] = ApiSecret,
            ["SmsBridge:Providers:smsleopard:Source"] = "ConfigBrand"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.SmsLeopard").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();

        (await sp.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = "Hi" })).Success.Should().BeTrue();
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("source").GetString().Should().Be("ConfigBrand");
    }

    [Theory]
    [InlineData(201, """{"success":true,"message":"private body","recipients":[{"id":"","cost":0,"number":"+254700000001","status":"invalid_phone"}]}""", false)]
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
                o.DefaultProvider = "smsleopard";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("smsleopard", new SmsProviderOptions { Type = SmsProviderType.SmsLeopard });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseSmsLeopard("smsleopard", o => { o.ApiKey = ApiKey; o.ApiSecret = ApiSecret; o.Source = "MyBrand"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.SmsLeopard").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("smsleopard");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(ApiSecret);
        logs.Should().NotContain("254700000001");
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
        logs.Should().Contain("Authorization: *");
    }

    private static SmsLeopardSmsProvider Create(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.SmsLeopard").Returns(_ => handler.ToHttpClient());
        return new SmsLeopardSmsProvider("smsleopard",
            new SmsLeopardOptions { ApiKey = ApiKey, ApiSecret = ApiSecret, Source = "MyBrand" }, factory);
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
