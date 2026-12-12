using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.FireText;

namespace SmsBridge.ProviderTests;

public sealed class FireTextProviderTests
{
    private const string Endpoint = "https://www.firetext.co.uk/api/sendsms";
    private const string ApiKey = "fixture-api-key";
    private const string Recipient = "+447700900123";
    private const string MessageBody = "Hello & goodbye £5 🌍";

    [Theory]
    [InlineData(null, "SMSBridge")]
    [InlineData("Override1", "Override1")]
    public async Task Send_PostsDocumentedFormFields(string? from, string sender)
    {
        using var handler = new MockHttpMessageHandler();
        string? query = null, mediaType = null, body = null, auth = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            query = request.RequestUri!.Query;
            auth = request.Headers.Authorization?.ToString();
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return Queued("msg-123ABC");
        });

        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = from });

        query.Should().BeEmpty("message content and credentials must not travel in the URL");
        auth.Should().BeNull();
        mediaType.Should().Be("application/x-www-form-urlencoded");
        var fields = ParseForm(body!);
        fields.Keys.Should().BeEquivalentTo("apiKey", "to", "from", "message", "unicode");
        fields["apiKey"].Should().Be(ApiKey);
        fields["to"].Should().Be("447700900123");
        fields["from"].Should().Be(sender);
        fields["message"].Should().Be(MessageBody);
        fields["unicode"].Should().Be("2"); // documented auto-detect, so non-GSM text is preserved
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("msg-123ABC");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, "7:0 Insufficient credit", false, false, "7")]
    [InlineData(200, "<html>private</html>", false, true, null)]
    [InlineData(500, "private", true, true, "500")]
    public async Task Send_HandlesStatusesAndHttpFailures(int status, string body, bool transient, bool ambiguous, string? code)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, "text/plain", body);
        var result = await Create(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("private");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task Send_UnreadableCharsetPreservesHttpClassification()
    {
        using var handler = new MockHttpMessageHandler();
        handler.When("*").Respond(_ =>
        {
            var content = new StringContent(FireTextResponseMapperTests.Queued);
            content.Headers.ContentType!.CharSet = "not-a-real-charset";
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = content };
        });
        var result = await Create(handler).SendAsync(Message());
        result.ErrorCode.Should().Be("503");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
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
    [InlineData("07700900123", "Hi", null, "invalid_recipient")]
    [InlineData("+447700900123,+447700900124", "Hi", null, "invalid_recipient")]
    [InlineData(Recipient, "Hi", "AB", "invalid_sender")]
    [InlineData(Recipient, "Hi", "TwelveChars1", "invalid_sender")]
    [InlineData(Recipient, "Hi", "My App", "invalid_sender")]
    [InlineData(Recipient, " ", null, "invalid_message")]
    public async Task Send_InvalidInputDoesNotSend(string to, string body, string? from, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Fact]
    public async Task Send_MessageOverDocumentedLimitDoesNotSend()
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = new string('a', 613) });
        result.ErrorCode.Should().Be("invalid_message");
    }

    [Theory]
    [InlineData(null, "SMSBridge")]
    [InlineData("key with space", "SMSBridge")]
    [InlineData(ApiKey, null)]
    [InlineData(ApiKey, "AB")]
    [InlineData(ApiKey, "Sender-ID")]
    public void Registration_RejectsInvalidSettings(string? key, string? from)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "fire");
        var act = () => builder.UseFireText("fire", o => { o.ApiKey = key; o.From = from; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "fire";
            o.Providers["fire"] = new SmsProviderOptions { Type = SmsProviderType.FireText };
        }).UseFireText("fire", o => { o.ApiKey = ApiKey; o.From = "SMSBridge"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.FireText);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.FireText");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationSends()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond(_ => Queued("msg-1"));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "fire",
            ["SmsBridge:Providers:fire:Type"] = "FireText",
            ["SmsBridge:Providers:fire:ApiKey"] = ApiKey,
            ["SmsBridge:Providers:fire:From"] = "SMSBridge"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.FireText").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, "1:0 Authentication error fixture-api-key private body", false)]
    [InlineData(503, "fixture-api-key private body", true)]
    public async Task SendAsync_RegisteredClientKeepsSecretsOutOfLogsAndSuppressesUnsafeFailover(int httpStatus, string body, bool ambiguous)
    {
        using var primary = new MockHttpMessageHandler();
        using var fallback = new MockHttpMessageHandler();
        primary.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)httpStatus, "text/plain", body);

        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddSmsBridge(o =>
            {
                o.DefaultProvider = "fire";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("fire", new SmsProviderOptions { Type = SmsProviderType.FireText });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseFireText("fire", o => { o.ApiKey = ApiKey; o.From = "SMSBridge"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.FireText").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("fire");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        capture.Entries.Should().NotBeEmpty();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(ApiKey);
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
    }

    private static HttpResponseMessage Queued(string id)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(FireTextResponseMapperTests.Queued) };
        response.Headers.Add("X-Message", id);
        return response;
    }

    private static Dictionary<string, string> ParseForm(string body) =>
        body.Split('&').Select(pair => pair.Split('=', 2)).ToDictionary(
            parts => WebUtility.UrlDecode(parts[0]), parts => WebUtility.UrlDecode(parts[1]));

    private static SmsMessage Message() => new() { To = Recipient, Body = "Hello" };

    private static FireTextSmsProvider Create(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.FireText").Returns(handler.ToHttpClient());
        return new FireTextSmsProvider("fire", new FireTextOptions { ApiKey = ApiKey, From = "SMSBridge" }, factory);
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
