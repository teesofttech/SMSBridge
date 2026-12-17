using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.Orange;

namespace SmsBridge.ProviderTests;

public sealed class OrangeProviderTests
{
    private const string TokenUrl = "https://api.orange.com/oauth/v3/token";
    private const string Endpoint = "https://api.orange.com/smsmessaging/v1/outbound/tel%3A%2B2250000/requests";
    private const string ClientId = "client-fixture";
    private const string ClientSecret = "secret-fixture";
    private const string Recipient = "+2250700000000";
    private const string MessageBody = "Hello from SMSBridge 🌍";

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(null, "MonService", "MonService")]
    [InlineData("Override", "MonService", "Override")]
    public async Task Send_GetsATokenAndPostsTheDocumentedRequest(string? from, string? configuredName, string? senderName)
    {
        HttpRequestMessage? tokenRequest = null, sendRequest = null;
        string? tokenBody = null, sendBody = null;
        using var tokens = new FixtureHandler(async (request, _, _) =>
        {
            tokenRequest = request;
            tokenBody = await request.Content!.ReadAsStringAsync();
            return Token("token-1");
        });
        using var messages = new FixtureHandler(async (request, _, _) =>
        {
            sendRequest = request;
            sendBody = await request.Content!.ReadAsStringAsync();
            return Response(201, OrangeResponseMapperTests.Created);
        });
        using var provider = CreateProvider(tokens, messages, senderName: configuredName);

        var result = await provider.SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = from });

        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("f42f42e0-2347-42ee-b027-2f882f7fa447");
        tokenRequest!.Method.Should().Be(HttpMethod.Post);
        tokenRequest.RequestUri!.AbsoluteUri.Should().Be(TokenUrl);
        tokenRequest.Headers.Authorization!.Scheme.Should().Be("Basic");
        tokenRequest.Headers.Authorization.Parameter.Should()
            .Be(Convert.ToBase64String(Encoding.UTF8.GetBytes($"{ClientId}:{ClientSecret}")));
        tokenRequest.Headers.Accept.Should().ContainSingle(a => a.MediaType == "application/json");
        tokenBody.Should().Be("grant_type=client_credentials");

        sendRequest!.Method.Should().Be(HttpMethod.Post);
        sendRequest.RequestUri!.OriginalString.Should().Be(Endpoint);
        sendRequest.Headers.Authorization!.Scheme.Should().Be("Bearer");
        sendRequest.Headers.Authorization.Parameter.Should().Be("token-1");
        using var json = JsonDocument.Parse(sendBody!);
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should().Equal("outboundSMSMessageRequest");
        var outbound = root.GetProperty("outboundSMSMessageRequest");
        outbound.GetProperty("address").GetString().Should().Be("tel:" + Recipient);
        outbound.GetProperty("senderAddress").GetString().Should().Be("tel:+2250000");
        outbound.GetProperty("outboundSMSTextMessage").GetProperty("message").GetString().Should().Be(MessageBody);
        if (senderName is null)
            outbound.TryGetProperty("senderName", out _).Should().BeFalse();
        else
            outbound.GetProperty("senderName").GetString().Should().Be(senderName);
    }

    [Fact]
    public async Task TokenIsReusedAndAcceptsTheDocumentedStringExpiry()
    {
        var clock = new ManualTimeProvider();
        using var tokens = new FixtureHandler((_, call, _) => Task.FromResult(Response(200,
            $$"""{"token_type":"Bearer","access_token":"token-{{call}}","expires_in":"3600"}""")));
        var used = new List<string?>();
        using var messages = new FixtureHandler((request, _, _) =>
        {
            used.Add(request.Headers.Authorization?.Parameter);
            return Task.FromResult(Response(201, OrangeResponseMapperTests.Created));
        });
        using var provider = CreateProvider(tokens, messages, clock: clock);

        (await Send(provider)).Success.Should().BeTrue();
        clock.Advance(TimeSpan.FromSeconds(3589));
        (await Send(provider)).Success.Should().BeTrue();
        clock.Advance(TimeSpan.FromSeconds(1));
        (await Send(provider)).Success.Should().BeTrue();

        used.Should().Equal("token-1", "token-1", "token-2");
    }

    // An expired token is refused with code 42; the message is not replayed, but the next send gets a new token.
    [Fact]
    public async Task Unauthorized_InvalidatesTheTokenWithoutReplayingTheMessage()
    {
        using var tokens = new FixtureHandler((_, call, _) => Task.FromResult(Token("token-" + call)));
        using var messages = new FixtureHandler((_, call, _) => Task.FromResult(call == 1
            ? Response(401, """{"code":42,"message":"Expired credentials","description":"private"}""")
            : Response(201, OrangeResponseMapperTests.Created)));
        using var provider = CreateProvider(tokens, messages);

        var failed = await Send(provider);
        failed.ErrorCode.Should().Be("42");
        failed.MayHaveBeenAccepted.Should().BeFalse();
        messages.Calls.Should().Be(1);
        (await Send(provider)).Success.Should().BeTrue();
        tokens.Calls.Should().Be(2);
        messages.Calls.Should().Be(2);
    }

    [Theory]
    [InlineData(401, "oauth_401", false)]
    [InlineData(429, "oauth_429", true)]
    [InlineData(503, "oauth_503", true)]
    public async Task TokenFailures_NeverSubmitTheSms(int status, string code, bool transient)
    {
        using var tokens = new FixtureHandler((_, _, _) => Task.FromResult(Response(status, """{"error":"invalid_client"}""")));
        using var messages = new FixtureHandler((_, _, _) => Task.FromResult(Response(201, OrangeResponseMapperTests.Created)));
        using var provider = CreateProvider(tokens, messages);

        var result = await Send(provider);

        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Orange");
        messages.Calls.Should().Be(0);
    }

    // An unsupported charset makes the token body unreadable; no SMS is sent and failover stays safe.
    [Fact]
    public async Task UnreadableTokenResponse_IsAnAuthenticationFailure()
    {
        using var tokens = new FixtureHandler((_, _, _) =>
        {
            var response = Response(200, """{"token_type":"Bearer","access_token":"token","expires_in":3600}""");
            response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json")
            {
                CharSet = "x-unsupported-charset"
            };
            return Task.FromResult(response);
        });
        using var messages = new FixtureHandler((_, _, _) => Task.FromResult(Response(201, OrangeResponseMapperTests.Created)));
        using var provider = CreateProvider(tokens, messages);

        var result = await Send(provider);

        result.ErrorCode.Should().Be("oauth_invalid_response");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
        messages.Calls.Should().Be(0);
    }

    [Theory]
    [InlineData("2250700000000", null, "Hello", "invalid_recipient")]
    [InlineData("+225 0700000000", null, "Hello", "invalid_recipient")]
    [InlineData("+1234567", null, "Hello", "invalid_recipient")]
    [InlineData("+1234567890123456", null, "Hello", "invalid_recipient")]
    [InlineData(Recipient, "Twelve chars", "Hello", "invalid_sender")]
    [InlineData(Recipient, "Mon-Service", "Hello", "invalid_sender")]
    [InlineData(Recipient, null, " ", "invalid_message")]
    public async Task Send_RejectsInvalidInputLocally(string to, string? from, string body, string code)
    {
        using var tokens = new FixtureHandler((_, _, _) => Task.FromResult(Token("token")));
        using var messages = new FixtureHandler((_, _, _) => Task.FromResult(Response(201, OrangeResponseMapperTests.Created)));
        using var provider = CreateProvider(tokens, messages);

        var result = await provider.SendAsync(new SmsMessage { To = to, Body = body, From = from });

        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
        tokens.Calls.Should().Be(0);
        messages.Calls.Should().Be(0);
    }

    [Theory]
    [InlineData("tel:+2250000", "tel%3A%2B2250000")]
    [InlineData("+2250000", "tel%3A%2B2250000")]
    [InlineData(" 2210000 ", "tel%3A%2B2210000")]
    public async Task Registration_NormalisesTheCountrySenderAddress(string configured, string encoded)
    {
        string? url = null;
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
            {
                o.DefaultProvider = "orange";
                o.Providers["orange"] = new SmsProviderOptions { Type = SmsProviderType.Orange };
            })
            .UseOrange("orange", o => { o.ClientId = ClientId; o.ClientSecret = ClientSecret; o.SenderAddress = configured; });
        services.AddHttpClient("SmsBridge.Orange.OAuth")
            .ConfigurePrimaryHttpMessageHandler(() => new FixtureHandler((_, _, _) => Task.FromResult(Token("token"))));
        services.AddHttpClient("SmsBridge.Orange").ConfigurePrimaryHttpMessageHandler(() => new FixtureHandler((request, _, _) =>
        {
            url = request.RequestUri!.OriginalString;
            return Task.FromResult(Response(201, OrangeResponseMapperTests.Created));
        }));
        using var sp = services.BuildServiceProvider();

        (await sp.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = "Hi" })).Success.Should().BeTrue();
        url.Should().Be($"https://api.orange.com/smsmessaging/v1/outbound/{encoded}/requests");
    }

    [Theory]
    [InlineData(null, ClientSecret, "tel:+2250000", null)]
    [InlineData("client id", ClientSecret, "tel:+2250000", null)]
    [InlineData(ClientId, null, "tel:+2250000", null)]
    [InlineData(ClientId, ClientSecret, null, null)]
    [InlineData(ClientId, ClientSecret, "tel:2250000", null)]
    [InlineData(ClientId, ClientSecret, "+225 0000", null)]
    [InlineData(ClientId, ClientSecret, "+225", null)]
    [InlineData(ClientId, ClientSecret, "tel:+2250000", "Twelve chars")]
    [InlineData(ClientId, ClientSecret, "tel:+2250000", "Mon_Service")]
    public void Registration_RejectsInvalidSettings(string? clientId, string? secret, string? senderAddress, string? senderName)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "orange");
        var act = () => builder.UseOrange("orange", o =>
        {
            o.ClientId = clientId; o.ClientSecret = secret; o.SenderAddress = senderAddress; o.SenderName = senderName;
        });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirectsOnBothClients()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "orange";
            o.Providers["orange"] = new SmsProviderOptions { Type = SmsProviderType.Orange };
        }).UseOrange("orange", o => { o.ClientId = ClientId; o.ClientSecret = ClientSecret; o.SenderAddress = "tel:+2250000"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.Orange);
        foreach (var name in new[] { "SmsBridge.Orange", "SmsBridge.Orange.OAuth" })
        {
            var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(name);
            while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
            handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
        }
    }

    [Fact]
    public async Task Registration_FromConfigurationSendsSenderName()
    {
        string? body = null;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "orange",
            ["SmsBridge:Providers:orange:Type"] = "Orange",
            ["SmsBridge:Providers:orange:ClientId"] = ClientId,
            ["SmsBridge:Providers:orange:ClientSecret"] = ClientSecret,
            ["SmsBridge:Providers:orange:SenderAddress"] = "tel:+2250000",
            ["SmsBridge:Providers:orange:SenderName"] = "Config Name"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.Orange.OAuth")
            .ConfigurePrimaryHttpMessageHandler(() => new FixtureHandler((_, _, _) => Task.FromResult(Token("token"))));
        services.AddHttpClient("SmsBridge.Orange").ConfigurePrimaryHttpMessageHandler(() => new FixtureHandler(async (request, _, _) =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return Response(201, OrangeResponseMapperTests.Created);
        }));
        using var sp = services.BuildServiceProvider();

        (await sp.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = "Hi" })).Success.Should().BeTrue();
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("outboundSMSMessageRequest").GetProperty("senderName").GetString().Should().Be("Config Name");
    }

    [Theory]
    [InlineData(400, """{"requestError":{"serviceException":{"messageId":"SVC0004","text":"private body","variables":"+2250700000000"}}}""", false)]
    [InlineData(500, "private body", true)]
    public async Task SendAsync_RegisteredClientRedactsLogsAndSuppressesUnsafeFailover(int httpStatus, string body, bool ambiguous)
    {
        using var fallback = new FixtureHandler((_, _, _) => Task.FromResult(Response(200, """{"success":true,"textId":"fallback"}""")));
        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddSmsBridge(o =>
            {
                o.DefaultProvider = "orange";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("orange", new SmsProviderOptions { Type = SmsProviderType.Orange });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseOrange("orange", o => { o.ClientId = ClientId; o.ClientSecret = ClientSecret; o.SenderAddress = "tel:+2250000"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.Orange.OAuth")
            .ConfigurePrimaryHttpMessageHandler(() => new FixtureHandler((_, _, _) => Task.FromResult(Token("private-token"))));
        services.AddHttpClient("SmsBridge.Orange")
            .ConfigurePrimaryHttpMessageHandler(() => new FixtureHandler((_, _, _) => Task.FromResult(Response(httpStatus, body))));
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("orange");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(ClientSecret);
        logs.Should().NotContain("private-token");
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
        logs.Should().Contain("Authorization: *");
    }

    private static OrangeSmsProvider CreateProvider(HttpMessageHandler tokens, HttpMessageHandler messages,
        string? senderName = null, TimeProvider? clock = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Orange.OAuth").Returns(_ => new HttpClient(tokens, disposeHandler: false));
        factory.CreateClient("SmsBridge.Orange").Returns(_ => new HttpClient(messages, disposeHandler: false));
        return new OrangeSmsProvider("orange", new OrangeOptions
        {
            ClientId = ClientId, ClientSecret = ClientSecret, SenderAddress = "2250000", SenderName = senderName
        }, factory, clock);
    }

    private static Task<SmsSendResult> Send(ISmsProvider provider) =>
        provider.SendAsync(new SmsMessage { To = Recipient, Body = "Hello" });

    private static HttpResponseMessage Token(string value) => Response(200,
        $$"""{"token_type":"Bearer","access_token":"{{value}}","expires_in":3600}""");

    private static HttpResponseMessage Response(int status, string body) =>
        new((HttpStatusCode)status) { Content = new StringContent(body) };

    private sealed class FixtureHandler(Func<HttpRequestMessage, int, CancellationToken,
        Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        private int _calls;
        public int Calls => Volatile.Read(ref _calls);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            send(request, Interlocked.Increment(ref _calls), ct);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private long _timestamp;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _timestamp;
        public void Advance(TimeSpan elapsed) => _timestamp += elapsed.Ticks;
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
