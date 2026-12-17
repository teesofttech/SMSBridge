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
using SmsBridge.Providers.OnfonMedia;

namespace SmsBridge.ProviderTests;

public sealed class OnfonMediaProviderTests
{
    private const string Endpoint = "https://api.onfonmedia.co.ke/v1/sms/SendBulkSMS";
    private const string AccessKey = "test-access-key";
    private const string ApiKey = "test-api-key";
    private const string ClientId = "test-client-id";
    private const string Recipient = "+254700000001";
    private const string MessageBody = "Hello from SMSBridge";

    [Theory]
    [InlineData(null, "MyBrand", MessageBody, false)]
    [InlineData("Override", "Override", "Habari 🌍", true)]
    public async Task Send_PostsTheDocumentedJsonWithTheAccessKeyHeader(string? from, string senderId, string text, bool unicode)
    {
        using var handler = new MockHttpMessageHandler();
        string? accessKey = null, mediaType = null, body = null;
        var hasAuthorization = true;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            accessKey = request.Headers.TryGetValues("AccessKey", out var values) ? values.Single() : null;
            hasAuthorization = request.Headers.Authorization is not null;
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(OnfonMediaResponseMapperTests.Success) };
        });

        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = text, From = from });

        accessKey.Should().Be(AccessKey);
        hasAuthorization.Should().BeFalse();
        mediaType.Should().Be("application/json");
        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should()
            .BeEquivalentTo("SenderId", "IsUnicode", "IsFlash", "MessageParameters", "ApiKey", "ClientId");
        root.GetProperty("SenderId").GetString().Should().Be(senderId);
        root.GetProperty("IsUnicode").GetBoolean().Should().Be(unicode);
        root.GetProperty("IsFlash").GetBoolean().Should().BeFalse();
        root.GetProperty("ApiKey").GetString().Should().Be(ApiKey);
        root.GetProperty("ClientId").GetString().Should().Be(ClientId);
        var parameters = root.GetProperty("MessageParameters");
        parameters.GetArrayLength().Should().Be(1);
        parameters[0].EnumerateObject().Select(p => p.Name).Should().Equal("Number", "Text");
        parameters[0].GetProperty("Number").GetString().Should().Be("254700000001");
        parameters[0].GetProperty("Text").GetString().Should().Be(text);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("fc103131-5931-4530-ba8e-aa223c769536");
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
        send.Respond("application/json", OnfonMediaResponseMapperTests.Success);
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
        handler.GetMatchCount(send).Should().Be(0);
    }

    [Theory]
    [InlineData(null, ApiKey, ClientId, "MyBrand")]
    [InlineData("access key", ApiKey, ClientId, "MyBrand")]
    [InlineData(AccessKey, null, ClientId, "MyBrand")]
    [InlineData(AccessKey, "api key", ClientId, "MyBrand")]
    [InlineData(AccessKey, ApiKey, null, "MyBrand")]
    [InlineData(AccessKey, ApiKey, "client id", "MyBrand")]
    [InlineData(AccessKey, ApiKey, ClientId, null)]
    [InlineData(AccessKey, ApiKey, ClientId, " MyBrand")]
    public void Registration_RejectsInvalidSettings(string? accessKey, string? apiKey, string? clientId, string? senderId)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "onfon");
        var act = () => builder.UseOnfonMedia("onfon", o =>
        {
            o.AccessKey = accessKey; o.ApiKey = apiKey; o.ClientId = clientId; o.SenderId = senderId;
        });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "onfon";
            o.Providers["onfon"] = new SmsProviderOptions { Type = SmsProviderType.OnfonMedia };
        }).UseOnfonMedia("onfon", o => { o.AccessKey = AccessKey; o.ApiKey = ApiKey; o.ClientId = ClientId; o.SenderId = "MyBrand"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.OnfonMedia);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.OnfonMedia");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationSendsTheSenderId()
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(OnfonMediaResponseMapperTests.Success) };
        });
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "onfon",
            ["SmsBridge:Providers:onfon:Type"] = "OnfonMedia",
            ["SmsBridge:Providers:onfon:AccessKey"] = AccessKey,
            ["SmsBridge:Providers:onfon:ApiKey"] = ApiKey,
            ["SmsBridge:Providers:onfon:ClientId"] = ClientId,
            ["SmsBridge:Providers:onfon:SenderId"] = "ConfigBrand"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.OnfonMedia").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();

        (await sp.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = "Hi" })).Success.Should().BeTrue();
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("SenderId").GetString().Should().Be("ConfigBrand");
    }

    [Theory]
    [InlineData(200, """{"ErrorCode":7,"ErrorDescription":"private body 254700000001"}""", false)]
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
                o.DefaultProvider = "onfon";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("onfon", new SmsProviderOptions { Type = SmsProviderType.OnfonMedia });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseOnfonMedia("onfon", o => { o.AccessKey = AccessKey; o.ApiKey = ApiKey; o.ClientId = ClientId; o.SenderId = "MyBrand"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.OnfonMedia").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("onfon");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(ApiKey);
        logs.Should().NotContain(ClientId);
        logs.Should().NotContain("254700000001");
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
        logs.Should().Contain("AccessKey: *");
    }

    private static OnfonMediaSmsProvider Create(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.OnfonMedia").Returns(_ => handler.ToHttpClient());
        return new OnfonMediaSmsProvider("onfon",
            new OnfonMediaOptions { AccessKey = AccessKey, ApiKey = ApiKey, ClientId = ClientId, SenderId = "MyBrand" }, factory);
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
