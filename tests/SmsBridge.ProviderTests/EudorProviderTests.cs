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
using SmsBridge.Providers.Eudor;

namespace SmsBridge.ProviderTests;

public sealed class EudorProviderTests
{
    private const string BaseUrl = "https://sms.eudor.example";
    private const string Endpoint = BaseUrl + "/v1/sms/send";
    private const string ApiKey = "test-api-key";
    private const string Recipient = "+2348012345678";
    private const string MessageBody = "Hello from SMSBridge 🌍";

    [Theory]
    [InlineData(null, "BANKXYZ", MessageBody, true)]
    [InlineData("MyBrand", "MyBrand", "Café £5 Ñoño {ok}", false)]
    [InlineData(null, "BANKXYZ", "Credited ₦5,000", true)]
    [InlineData(null, "BANKXYZ", "Page\fbreak", false)]
    public async Task Send_PostsDocumentedJsonWithBearerAuth(string? from, string sender, string text, bool unicode)
    {
        using var handler = new MockHttpMessageHandler();
        string? scheme = null, parameter = null, mediaType = null, body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            scheme = request.Headers.Authorization?.Scheme;
            parameter = request.Headers.Authorization?.Parameter;
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(EudorResponseMapperTests.Success) };
        });

        var result = await Create(handler).SendAsync(new SmsMessage { To = Recipient, Body = text, From = from });

        scheme.Should().Be("Bearer");
        parameter.Should().Be(ApiKey);
        mediaType.Should().Be("application/json");
        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("ref_id", "sender_id", "recipient", "message", "unicode");
        root.GetProperty("ref_id").GetString().Should().MatchRegex("^[0-9a-f]{15}$");
        root.GetProperty("sender_id").GetString().Should().Be(sender);
        root.GetProperty("recipient").GetString().Should().Be(Recipient);
        root.GetProperty("message").GetString().Should().Be(text);
        root.GetProperty("unicode").GetBoolean().Should().Be(unicode);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("sms-5f4g3d2s2c");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task Send_UsesAFreshReferenceForEveryRequest()
    {
        using var handler = new MockHttpMessageHandler();
        var references = new List<string>();
        handler.When(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            references.Add(json.RootElement.GetProperty("ref_id").GetString()!);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(EudorResponseMapperTests.Success) };
        });
        var provider = Create(handler);
        await provider.SendAsync(Message());
        await provider.SendAsync(Message());
        references.Should().HaveCount(2).And.OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData("https://sms.eudor.example/")]
    [InlineData("https://sms.eudor.example")]
    public async Task Send_JoinsBaseUrlWithoutDoubleSlash(string baseUrl)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond("application/json", EudorResponseMapperTests.Success);
        var result = await Create(handler, baseUrl).SendAsync(Message());
        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(400, """{"error":"invalid_recipient","error_description":"Recipient +2348012345678 is invalid."}""", false, false, "invalid_recipient")]
    [InlineData(401, "Unauthorised private", false, false, "401")]
    [InlineData(429, """{"error":"rate_limited","error_description":"Too many requests"}""", true, false, "rate_limited")]
    [InlineData(429, "{}", true, true, "429")]
    [InlineData(200, "<html>private</html>", false, true, null)]
    [InlineData(500, "<html>private</html>", true, true, "500")]
    public async Task Send_HandlesErrorsAndMalformedResponses(int status, string body, bool transient, bool ambiguous, string? code)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, "application/json", body);
        var result = await Create(handler).SendAsync(Message());
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("private").And.NotContain(Recipient);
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
    [InlineData("08012345678", "Hi", null, "invalid_recipient")]
    [InlineData("+2348012345678,+2348012345679", "Hi", null, "invalid_recipient")]
    [InlineData(Recipient, "Hi", " MyBrand", "invalid_sender")]
    [InlineData(Recipient, " ", null, "invalid_message")]
    public async Task Send_InvalidInputDoesNotSend(string to, string body, string? from, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(null, ApiKey, "BANKXYZ")]
    [InlineData("http://sms.eudor.example", ApiKey, "BANKXYZ")]
    [InlineData("sms.eudor.example", ApiKey, "BANKXYZ")]
    [InlineData("https://user:pass@sms.eudor.example", ApiKey, "BANKXYZ")]
    [InlineData("https://sms.eudor.example?x=1", ApiKey, "BANKXYZ")]
    [InlineData(BaseUrl, null, "BANKXYZ")]
    [InlineData(BaseUrl, "Bearer key", "BANKXYZ")]
    [InlineData(BaseUrl, ApiKey, null)]
    [InlineData(BaseUrl, ApiKey, " BANKXYZ")]
    public void Registration_RejectsInvalidSettings(string? baseUrl, string? key, string? senderId)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "eudor");
        var act = () => builder.UseEudor("eudor", o => { o.BaseUrl = baseUrl; o.ApiKey = key; o.SenderId = senderId; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Theory]
    [InlineData(" https://api.client.example \n")]
    [InlineData("https://api.client.example/")]
    [InlineData("https://api.client.example/v1")]
    [InlineData("https://api.client.example/v1/")]
    public async Task Registration_NormalisesBaseUrl(string baseUrl)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, "https://api.client.example/v1/sms/send").Respond("application/json", EudorResponseMapperTests.Success);
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "eudor";
            o.Providers["eudor"] = new SmsProviderOptions { Type = SmsProviderType.Eudor };
        }).UseEudor("eudor", o => { o.BaseUrl = baseUrl; o.ApiKey = ApiKey; o.SenderId = "BANKXYZ"; });
        services.AddHttpClient("SmsBridge.Eudor").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task Registration_KeepsAPathPrefix()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, "https://gateway.client.example/eudor/v1/sms/send").Respond("application/json", EudorResponseMapperTests.Success);
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "eudor";
            o.Providers["eudor"] = new SmsProviderOptions { Type = SmsProviderType.Eudor };
        }).UseEudor("eudor", o => { o.BaseUrl = "https://gateway.client.example/eudor"; o.ApiKey = ApiKey; o.SenderId = "BANKXYZ"; });
        services.AddHttpClient("SmsBridge.Eudor").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        (await sp.GetRequiredService<ISmsClient>().SendAsync(Message())).Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "eudor";
            o.Providers["eudor"] = new SmsProviderOptions { Type = SmsProviderType.Eudor };
        }).UseEudor("eudor", o => { o.BaseUrl = BaseUrl; o.ApiKey = ApiKey; o.SenderId = "BANKXYZ"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.Eudor);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.Eudor");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationUsesProvisionedHost()
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, "https://api.client.example/v1/sms/send").Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(EudorResponseMapperTests.Success) };
        });
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "eudor",
            ["SmsBridge:Providers:eudor:Type"] = "Eudor",
            ["SmsBridge:Providers:eudor:BaseUrl"] = "https://api.client.example",
            ["SmsBridge:Providers:eudor:ApiKey"] = ApiKey,
            ["SmsBridge:Providers:eudor:SenderId"] = "ConfigBrand"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.Eudor").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("sender_id").GetString().Should().Be("ConfigBrand");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(400, """{"error":"invalid_recipient","error_description":"test-api-key +2348012345678 private body"}""", false)]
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
                o.DefaultProvider = "eudor";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("eudor", new SmsProviderOptions { Type = SmsProviderType.Eudor });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseEudor("eudor", o => { o.BaseUrl = BaseUrl; o.ApiKey = ApiKey; o.SenderId = "BANKXYZ"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.Eudor").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("eudor");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(ApiKey);
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
        logs.Should().Contain("Authorization: *");
    }

    private static SmsMessage Message() => new() { To = Recipient, Body = "Hello" };

    private static EudorSmsProvider Create(MockHttpMessageHandler handler, string baseUrl = BaseUrl)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Eudor").Returns(_ => handler.ToHttpClient());
        return new EudorSmsProvider("eudor", new EudorOptions { BaseUrl = baseUrl, ApiKey = ApiKey, SenderId = "BANKXYZ" }, factory);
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
