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
using SmsBridge.Providers.FortySixElks;

namespace SmsBridge.ProviderTests;

public sealed class FortySixElksProviderTests
{
    private const string Endpoint = "https://api.46elks.com/a1/sms";
    private const string Username = "u0123456789abcdef";
    private const string Password = "fixture-password&=+";
    private const string Recipient = "+46700000000";
    private const string MessageBody = "Hej & hallå 🌍";

    [Theory]
    [InlineData(null, "MyApp", null)]
    [InlineData("+46766861004", "+46766861004", "https://user:pass@example.com/elks/dlr?x=1&y=2")]
    public async Task Send_PostsFormFieldsWithBasicAuth(string? from, string sender, string? callback)
    {
        using var handler = new MockHttpMessageHandler();
        string? scheme = null, parameter = null, accept = null, mediaType = null, body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            scheme = request.Headers.Authorization?.Scheme;
            parameter = request.Headers.Authorization?.Parameter;
            accept = request.Headers.Accept.ToString();
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent(FortySixElksResponseMapperTests.Created) };
        });

        var result = await Create(handler, callback).SendAsync(new SmsMessage
        { To = Recipient, Body = MessageBody, From = from });

        scheme.Should().Be("Basic");
        Encoding.UTF8.GetString(Convert.FromBase64String(parameter!)).Should().Be($"{Username}:{Password}");
        accept.Should().Be("application/json");
        mediaType.Should().Be("application/x-www-form-urlencoded");
        var fields = ParseForm(body!);
        fields["from"].Should().Be(sender);
        fields["to"].Should().Be(Recipient);
        fields["message"].Should().Be(MessageBody);
        if (callback is null)
        {
            fields.Should().HaveCount(3).And.NotContainKey("whendelivered");
        }
        else
        {
            fields.Should().HaveCount(4);
            fields["whendelivered"].Should().Be(callback);
        }
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("s70df59406a1b4643b96f3f91e0bfb7b0");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, "text/plain", "not json", false, true)]
    [InlineData(401, "text/plain", "API access denied private", false, false)]
    [InlineData(403, "text/plain", "Not enough credits private", false, false)]
    [InlineData(400, "text/plain", "Invalid to private", false, false)]
    [InlineData(429, "text/plain", "private", true, true)]
    [InlineData(500, "text/html", "<html>private</html>", true, true)]
    public async Task Send_HandlesPlainTextAndHttpFailures(int status, string mediaType, string body, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, mediaType, body);
        var result = await Create(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("private");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, null, false, true)]
    [InlineData(401, "401", false, false)]
    [InlineData(408, "408", true, true)]
    [InlineData(429, "429", true, true)]
    [InlineData(503, "503", true, true)]
    public async Task Send_UnreadableCharsetPreservesHttpClassification(int status, string? code, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.When("*").Respond(_ =>
        {
            var content = new StringContent(FortySixElksResponseMapperTests.Created);
            content.Headers.ContentType!.CharSet = "not-a-real-charset";
            return new HttpResponseMessage((HttpStatusCode)status) { Content = content };
        });
        var result = await Create(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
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
    [InlineData("46700000000", "Hello", null, "invalid_recipient")]
    [InlineData("0700000000", "Hello", null, "invalid_recipient")]
    [InlineData("+46700000000,+46700000001", "Hello", null, "invalid_recipient")]
    [InlineData("+0700000000", "Hello", null, "invalid_recipient")]
    [InlineData("+4670000000000000", "Hello", null, "invalid_recipient")]
    [InlineData(Recipient, "Hello", "TwelveChars1", "invalid_sender")]
    [InlineData(Recipient, "Hello", "1Company", "invalid_sender")]
    [InlineData(Recipient, "Hello", "My App", "invalid_sender")]
    [InlineData(Recipient, " ", null, "invalid_message")]
    public async Task Send_InvalidInputDoesNotSend(string to, string body, string? from, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(null, "secret", "MyApp", null)]
    [InlineData("u1", null, "MyApp", null)]
    [InlineData("u:1", "secret", "MyApp", null)]
    [InlineData("u1 ", "secret", "MyApp", null)]
    [InlineData("u1", " secret", "MyApp", null)]
    [InlineData("u1", "secret", null, null)]
    [InlineData("u1", "secret", "TwelveChars1", null)]
    [InlineData("u1", "secret", "46700000000", null)]
    [InlineData("u1", "secret", "MyApp", "not a url")]
    [InlineData("u1", "secret", "MyApp", "/relative")]
    [InlineData("u1", "secret", "MyApp", "ftp://example.com/dlr")]
    [InlineData("u1", "secret", "MyApp", "https://example.com/dlr#frag")]
    public void Registration_RejectsInvalidSettings(string? user, string? password, string? from, string? callback)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "elks");
        var act = () => builder.UseFortySixElks("elks", o =>
        { o.ApiUsername = user; o.ApiPassword = password; o.From = from; o.CallbackUrl = callback; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "elks";
            o.Providers["elks"] = new SmsProviderOptions { Type = SmsProviderType.FortySixElks };
        }).UseFortySixElks("elks", o => { o.ApiUsername = Username; o.ApiPassword = Password; o.From = "MyApp"; });
        using var sp = services.BuildServiceProvider();
        sp.GetRequiredService<ISmsClient>().Should().NotBeNull();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.FortySixElks);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.FortySixElks");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Theory]
    [InlineData(401, "API access denied for fixture-password&=+ +46700000000 private body", false)]
    [InlineData(429, "private body +46700000000", true)]
    public async Task SendAsync_RegisteredClientSuppressesSensitiveLogsAndDoesNotFailOver(
        int httpStatus, string body, bool ambiguous)
    {
        using var primary = new MockHttpMessageHandler();
        using var fallback = new MockHttpMessageHandler();
        primary.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)httpStatus, "text/plain", body);

        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddSmsBridge(o =>
            {
                o.DefaultProvider = "elks";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("elks", new SmsProviderOptions { Type = SmsProviderType.FortySixElks });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseFortySixElks("elks", o =>
            {
                o.ApiUsername = Username; o.ApiPassword = Password; o.From = "MyApp";
                o.CallbackUrl = "https://hook-user:hook-secret@example.com/dlr";
            })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.FortySixElks").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("elks");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.IsTransientFailure.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        capture.Entries.Should().NotBeEmpty();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(Password);
        logs.Should().NotContain(Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Username}:{Password}")));
        logs.Should().NotContain("hook-secret");
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
        logs.Should().Contain("Authorization: *");
    }

    [Fact]
    public async Task Registration_FromConfigurationSendsWithCallback()
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent(FortySixElksResponseMapperTests.Created) };
        });
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SmsBridge:DefaultProvider"] = "elks",
                ["SmsBridge:Providers:elks:Type"] = "FortySixElks",
                ["SmsBridge:Providers:elks:ApiUsername"] = Username,
                ["SmsBridge:Providers:elks:ApiPassword"] = Password,
                ["SmsBridge:Providers:elks:From"] = "MyApp",
                ["SmsBridge:Providers:elks:CallbackUrl"] = "  https://example.com/elks \n"
            }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.FortySixElks").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        ParseForm(body!)["whendelivered"].Should().Be("https://example.com/elks");
        handler.VerifyNoOutstandingExpectation();
    }

    private static Dictionary<string, string> ParseForm(string body) =>
        body.Split('&').Select(pair => pair.Split('=', 2)).ToDictionary(
            parts => WebUtility.UrlDecode(parts[0]), parts => WebUtility.UrlDecode(parts[1]));

    private static SmsMessage Message() => new() { To = Recipient, Body = "Hello" };

    private static FortySixElksSmsProvider Create(MockHttpMessageHandler handler, string? callback = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.FortySixElks").Returns(handler.ToHttpClient());
        return new FortySixElksSmsProvider("elks", new FortySixElksOptions
        { ApiUsername = Username, ApiPassword = Password, From = "MyApp", CallbackUrl = callback }, factory);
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
