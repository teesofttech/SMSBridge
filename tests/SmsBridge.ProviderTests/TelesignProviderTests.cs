using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.Telesign;

namespace SmsBridge.ProviderTests;

public sealed class TelesignProviderTests
{
    private const string Endpoint = "https://rest-ww.telesign.com/v1/messaging";
    private const string CustomerId = "FFFFFFFF-EEEE-DDDD-1234-AB1234567890";
    private const string ApiKey = "ABC12345yusumoN6BYsBVkh+yRJ5czgsnCehZaOYldPJdmFh6NeX8kunZ2zU1YWaUw/0wV6xfw==";
    private const string Recipient = "+15558675309";
    private const string MessageBody = "Your code is 1234 & more 🌍";

    [Theory]
    [InlineData("ARN")]
    [InlineData("OTP")]
    public async Task Send_PostsDocumentedFormFieldsWithBasicAuth(string messageType)
    {
        using var handler = new MockHttpMessageHandler();
        string? scheme = null, parameter = null, mediaType = null, body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            scheme = request.Headers.Authorization?.Scheme;
            parameter = request.Headers.Authorization?.Parameter;
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(TelesignResponseMapperTests.InProgress) };
        });

        var result = await Create(handler, messageType).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        // Basic: base64 of the UTF-8 "CustomerID:APIKey", with the API key used as-is.
        scheme.Should().Be("Basic");
        Encoding.UTF8.GetString(Convert.FromBase64String(parameter!)).Should().Be($"{CustomerId}:{ApiKey}");
        mediaType.Should().Be("application/x-www-form-urlencoded");
        var fields = ParseForm(body!);
        fields.Keys.Should().BeEquivalentTo("phone_number", "message", "message_type");
        fields["phone_number"].Should().Be("15558675309");
        fields["message"].Should().Be(MessageBody);
        fields["message_type"].Should().Be(messageType);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("0123456789ABCDEF0123456789ABCDEF");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(401, """{"reference_id":"R1","status":{"code":10022,"description":"Invalid API key private"}}""", false, false, "10022")]
    [InlineData(429, """{"reference_id":"R1","status":{"code":10019,"description":"Rate Limit Exceeded"}}""", true, false, "10019")]
    [InlineData(200, "<html>private</html>", false, true, null)]
    [InlineData(502, "<html>private</html>", true, true, "502")]
    public async Task Send_HandlesErrorsAndMalformedResponses(int status, string body, bool transient, bool ambiguous, string? code)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, "application/json", body);
        var result = await Create(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("private");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public async Task Send_ClassifiesTransportFailures(bool dns)
    {
        using var handler = new MockHttpMessageHandler();
        handler.When("*").Throw(new HttpRequestException(dns ? HttpRequestError.NameResolutionError : HttpRequestError.ConnectionError));
        var result = await Create(handler).SendAsync(Message());
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().Be(!dns);
    }

    [Fact]
    public async Task Send_TimeoutIsTransientAndUncertain()
    {
        using var handler = new MockHttpMessageHandler();
        handler.When("*").Throw(new TaskCanceledException());
        var result = await Create(handler).SendAsync(Message());
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Fact]
    public async Task Send_PropagatesCallerCancellation()
    {
        using var handler = new MockHttpMessageHandler();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var act = () => Create(handler).SendAsync(Message(), cancellation.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData("05558675309", "Hi", "invalid_recipient")]
    [InlineData("+1 555 867 5309", "Hi", "invalid_recipient")]
    [InlineData("+15558675309,+15558675310", "Hi", "invalid_recipient")]
    [InlineData(Recipient, " ", "invalid_message")]
    public async Task Send_InvalidInputDoesNotSend(string to, string body, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body });
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Fact]
    public async Task Send_MessageOverDocumentedLimitDoesNotSend()
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = new string('a', 1601) });
        result.ErrorCode.Should().Be("invalid_message");
    }

    [Theory]
    [InlineData(null, ApiKey, "ARN")]
    [InlineData("id:with:colon", ApiKey, "ARN")]
    [InlineData(CustomerId, null, "ARN")]
    [InlineData(CustomerId, "key with space", "ARN")]
    [InlineData(CustomerId, ApiKey, "SMS")]
    [InlineData(CustomerId, ApiKey, "")]
    public void Registration_RejectsInvalidSettings(string? customerId, string? apiKey, string messageType)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "ts");
        var act = () => builder.UseTelesign("ts", o => { o.CustomerId = customerId; o.ApiKey = apiKey; o.MessageType = messageType; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "ts";
            o.Providers["ts"] = new SmsProviderOptions { Type = SmsProviderType.Telesign };
        }).UseTelesign("ts", o => { o.CustomerId = CustomerId; o.ApiKey = ApiKey; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.Telesign);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.Telesign");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationNormalisesMessageType()
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(TelesignResponseMapperTests.InProgress) };
        });
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "ts",
            ["SmsBridge:Providers:ts:Type"] = "Telesign",
            ["SmsBridge:Providers:ts:CustomerId"] = CustomerId,
            ["SmsBridge:Providers:ts:ApiKey"] = ApiKey,
            ["SmsBridge:Providers:ts:MessageType"] = "mkt"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.Telesign").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        ParseForm(body!)["message_type"].Should().Be("MKT");
    }

    [Theory]
    [InlineData(400, """{"reference_id":"R1","status":{"code":11000,"description":"+15558675309 private body"}}""", false)]
    [InlineData(500, """{"reference_id":"R1","status":{"code":10000,"description":"private body"}}""", true)]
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
                o.DefaultProvider = "ts";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("ts", new SmsProviderOptions { Type = SmsProviderType.Telesign });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseTelesign("ts", o => { o.CustomerId = CustomerId; o.ApiKey = ApiKey; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.Telesign").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("ts");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(ApiKey);
        logs.Should().NotContain(Convert.ToBase64String(Encoding.UTF8.GetBytes($"{CustomerId}:{ApiKey}")));
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
        logs.Should().Contain("Authorization: *");
    }

    private static Dictionary<string, string> ParseForm(string body) =>
        body.Split('&').Select(pair => pair.Split('=', 2)).ToDictionary(
            parts => WebUtility.UrlDecode(parts[0]), parts => WebUtility.UrlDecode(parts[1]));

    private static SmsMessage Message() => new() { To = Recipient, Body = "Hello" };

    private static TelesignSmsProvider Create(MockHttpMessageHandler handler, string messageType = "ARN")
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Telesign").Returns(handler.ToHttpClient());
        return new TelesignSmsProvider("ts", new TelesignOptions { CustomerId = CustomerId, ApiKey = ApiKey, MessageType = messageType }, factory);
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
