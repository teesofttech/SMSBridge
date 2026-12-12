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
using SmsBridge.Providers.TheSmsWorks;

namespace SmsBridge.ProviderTests;

public sealed class TheSmsWorksProviderTests
{
    private const string Endpoint = "https://api.thesmsworks.co.uk/v1/message/send";
    private const string Token = "JWT eyJhbGciOiJIUzI1NiJ9.fixture.signature";
    private const string Recipient = "+447700900000";
    private const string MessageBody = "Hello from SMSBridge £5 🌍";

    [Theory]
    [InlineData(null, "SMSBridge", null)]
    [InlineData("447700900123", "447700900123", "https://example.com/dlr?k=v")]
    public async Task Send_PostsJsonWithTokenAsAuthorizationValue(string? from, string sender, string? reportUrl)
    {
        using var handler = new MockHttpMessageHandler();
        string? authorization = null, accept = null, mediaType = null, body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            authorization = request.Headers.TryGetValues("Authorization", out var values) ? string.Join(",", values) : null;
            accept = request.Headers.Accept.ToString();
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent(TheSmsWorksResponseMapperTests.Accepted) };
        });

        var result = await Create(handler, reportUrl).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = from });

        // The docs show the dashboard token as the whole header value, with no added scheme.
        authorization.Should().Be(Token);
        accept.Should().Be("application/json");
        mediaType.Should().Be("application/json");
        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        var expected = reportUrl is null
            ? new[] { "sender", "destination", "content" }
            : new[] { "sender", "destination", "content", "deliveryreporturl" };
        root.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(expected);
        root.GetProperty("sender").GetString().Should().Be(sender);
        root.GetProperty("destination").GetString().Should().Be("447700900000");
        root.GetProperty("content").GetString().Should().Be(MessageBody);
        if (reportUrl is not null)
            root.GetProperty("deliveryreporturl").GetString().Should().Be(reportUrl);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("5ee9d6ba3b4f0b0f7c2b0a11");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(201, "text/html", "<html>private</html>", false, true, null)]
    [InlineData(400, "application/json", """{"code":4004,"message":"private"}""", false, false, "4004")]
    [InlineData(401, "text/plain", "private", false, false, "401")]
    [InlineData(402, "application/json", """{"code":4021}""", false, false, "4021")]
    [InlineData(503, "text/html", "<html>private</html>", true, true, "503")]
    public async Task Send_HandlesErrorsAndMalformedResponses(int status, string mediaType, string body,
        bool transient, bool ambiguous, string? code)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, mediaType, body);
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
    [InlineData("07700900000", "Hi", null, "invalid_destination")]
    [InlineData("00447700900000", "Hi", null, "invalid_destination")]
    [InlineData("+447700900000,+447700900001", "Hi", null, "invalid_destination")]
    [InlineData(Recipient, "Hi", "TwelveChars1", "invalid_sender")]
    [InlineData(Recipient, "Hi", "My App", "invalid_sender")]
    [InlineData(Recipient, "Hi", "AB", "invalid_sender")]
    [InlineData(Recipient, "Hi", "1234567890123456", "invalid_sender")]
    [InlineData(Recipient, " ", null, "invalid_message")]
    public async Task Send_InvalidInputDoesNotSend(string to, string body, string? from, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(null, "SMSBridge", null)]
    [InlineData("JWT token\nwith newline", "SMSBridge", null)]
    [InlineData(" JWT padded", "SMSBridge", null)]
    [InlineData(Token, null, null)]
    [InlineData(Token, "My App", null)]
    [InlineData(Token, "SMSBridge", "ftp://example.com/dlr")]
    [InlineData(Token, "SMSBridge", "https://example.com/dlr#frag")]
    public void Registration_RejectsInvalidSettings(string? token, string? sender, string? reportUrl)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "works");
        var act = () => builder.UseTheSmsWorks("works", o => { o.JwtToken = token; o.Sender = sender; o.DeliveryReportUrl = reportUrl; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "works";
            o.Providers["works"] = new SmsProviderOptions { Type = SmsProviderType.TheSmsWorks };
        }).UseTheSmsWorks("works", o => { o.JwtToken = Token; o.Sender = "SMSBridge"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.TheSmsWorks);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.TheSmsWorks");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationSends()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint)
            .Respond(HttpStatusCode.Created, "application/json", TheSmsWorksResponseMapperTests.Accepted);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "works",
            ["SmsBridge:Providers:works:Type"] = "TheSmsWorks",
            ["SmsBridge:Providers:works:JwtToken"] = Token,
            ["SmsBridge:Providers:works:Sender"] = "SMSBridge"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.TheSmsWorks").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(400, """{"code":4004,"message":"JWT eyJhbGciOiJIUzI1NiJ9 +447700900000 private body"}""", false)]
    [InlineData(504, "private body", true)]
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
                o.DefaultProvider = "works";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("works", new SmsProviderOptions { Type = SmsProviderType.TheSmsWorks });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseTheSmsWorks("works", o => { o.JwtToken = Token; o.Sender = "SMSBridge"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.TheSmsWorks").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("works");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain("eyJhbGciOiJIUzI1NiJ9");
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
        logs.Should().Contain("Authorization: *");
    }

    private static SmsMessage Message() => new() { To = Recipient, Body = "Hello" };

    private static TheSmsWorksSmsProvider Create(MockHttpMessageHandler handler, string? reportUrl = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.TheSmsWorks").Returns(handler.ToHttpClient());
        return new TheSmsWorksSmsProvider("works", new TheSmsWorksOptions
        { JwtToken = Token, Sender = "SMSBridge", DeliveryReportUrl = reportUrl }, factory);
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
