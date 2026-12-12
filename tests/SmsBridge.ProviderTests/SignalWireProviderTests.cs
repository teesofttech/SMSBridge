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
using SmsBridge.Providers.SignalWire;

namespace SmsBridge.ProviderTests;

public sealed class SignalWireProviderTests
{
    private const string ProjectId = "ea108133-d6b3-407c-9536-9fad8a929a6a";
    private const string Token = "PTfixture0123456789token";
    private const string Endpoint = "https://acme.signalwire.com/api/laml/2010-04-01/Accounts/" + ProjectId + "/Messages";
    private const string Recipient = "+15557654321";
    private const string MessageBody = "Hello & goodbye 🌍";

    [Theory]
    [InlineData(null, "+15551234567", null)]
    [InlineData("+15550001111", "+15550001111", "https://example.com/status?x=1")]
    public async Task Send_PostsDocumentedFormFieldsWithBasicAuth(string? from, string sender, string? callback)
    {
        using var handler = new MockHttpMessageHandler();
        string? scheme = null, parameter = null, mediaType = null, body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            scheme = request.Headers.Authorization?.Scheme;
            parameter = request.Headers.Authorization?.Parameter;
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent(SignalWireResponseMapperTests.Created) };
        });

        var result = await Create(handler, callback).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = from });

        scheme.Should().Be("Basic");
        Encoding.UTF8.GetString(Convert.FromBase64String(parameter!)).Should().Be($"{ProjectId}:{Token}");
        mediaType.Should().Be("application/x-www-form-urlencoded");
        var fields = ParseForm(body!);
        var expected = callback is null ? new[] { "To", "From", "Body" } : new[] { "To", "From", "Body", "StatusCallback" };
        fields.Keys.Should().BeEquivalentTo(expected);
        fields["To"].Should().Be(Recipient);
        fields["From"].Should().Be(sender);
        fields["Body"].Should().Be(MessageBody);
        if (callback is not null)
            fields["StatusCallback"].Should().Be(callback);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("0a059168-ead0-41af-9d1f-343dae832527");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(401, "text/plain", "Unauthorized", false, false, "401")]
    [InlineData(422, "application/json", """{"code":"21211","message":"private"}""", false, false, "21211")]
    [InlineData(201, "text/html", "<html>private</html>", false, true, null)]
    [InlineData(502, "text/html", "<html>private</html>", true, true, "502")]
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
    [InlineData("15557654321", "Hi", null, "invalid_recipient")]
    [InlineData("+1 555 765 4321", "Hi", null, "invalid_recipient")]
    [InlineData("+15557654321,+15557654322", "Hi", null, "invalid_recipient")]
    [InlineData(Recipient, "Hi", "MyBrand", "invalid_sender")]
    [InlineData(Recipient, " ", null, "invalid_message")]
    public async Task Send_InvalidInputDoesNotSend(string to, string body, string? from, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(null, ProjectId, Token, "+15551234567", null)]
    [InlineData("acme.signalwire.com", ProjectId, Token, "+15551234567", null)]
    [InlineData("-acme", ProjectId, Token, "+15551234567", null)]
    [InlineData("acme", null, Token, "+15551234567", null)]
    [InlineData("acme", "project/../id", Token, "+15551234567", null)]
    [InlineData("acme", ProjectId, null, "+15551234567", null)]
    [InlineData("acme", ProjectId, "token with space", "+15551234567", null)]
    [InlineData("acme", ProjectId, Token, "15551234567", null)]
    [InlineData("acme", ProjectId, Token, "+15551234567", "ftp://example.com/s")]
    public void Registration_RejectsInvalidSettings(string? space, string? project, string? token, string? from, string? callback)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "sw");
        var act = () => builder.UseSignalWire("sw", o =>
        { o.SpaceName = space; o.ProjectId = project; o.ApiToken = token; o.From = from; o.StatusCallbackUrl = callback; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "sw";
            o.Providers["sw"] = new SmsProviderOptions { Type = SmsProviderType.SignalWire };
        }).UseSignalWire("sw", o => { o.SpaceName = "acme"; o.ProjectId = ProjectId; o.ApiToken = Token; o.From = "+15551234567"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.SignalWire);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.SignalWire");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationSends()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond(HttpStatusCode.Created, "application/json", SignalWireResponseMapperTests.Created);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "sw",
            ["SmsBridge:Providers:sw:Type"] = "SignalWire",
            ["SmsBridge:Providers:sw:SpaceName"] = "ACME",
            ["SmsBridge:Providers:sw:ProjectId"] = ProjectId,
            ["SmsBridge:Providers:sw:ApiToken"] = Token,
            ["SmsBridge:Providers:sw:From"] = "+15551234567"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.SignalWire").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(422, """{"code":"21211","message":"PTfixture0123456789token +15557654321 private body"}""", false)]
    [InlineData(503, "private body", true)]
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
                o.DefaultProvider = "sw";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("sw", new SmsProviderOptions { Type = SmsProviderType.SignalWire });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseSignalWire("sw", o => { o.SpaceName = "acme"; o.ProjectId = ProjectId; o.ApiToken = Token; o.From = "+15551234567"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.SignalWire").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("sw");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(Token);
        logs.Should().NotContain(Convert.ToBase64String(Encoding.UTF8.GetBytes($"{ProjectId}:{Token}")));
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
        logs.Should().Contain("Authorization: *");
    }

    private static Dictionary<string, string> ParseForm(string body) =>
        body.Split('&').Select(pair => pair.Split('=', 2)).ToDictionary(
            parts => WebUtility.UrlDecode(parts[0]), parts => WebUtility.UrlDecode(parts[1]));

    private static SmsMessage Message() => new() { To = Recipient, Body = "Hello" };

    private static SignalWireSmsProvider Create(MockHttpMessageHandler handler, string? callback = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.SignalWire").Returns(handler.ToHttpClient());
        return new SignalWireSmsProvider("sw", new SignalWireOptions
        {
            SpaceName = "acme", ProjectId = ProjectId, ApiToken = Token, From = "+15551234567", StatusCallbackUrl = callback
        }, factory);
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
