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
using SmsBridge.Providers.MultiTexter;

namespace SmsBridge.ProviderTests;

public sealed class MultiTexterProviderTests
{
    private const string Endpoint = "https://app.multitexter.com/v2/app/sms";
    private const string Email = "account@example.com";
    private const string Password = "fixture-password&=\"";
    private const string Recipient = "+2348012345678";
    private const string MessageBody = "Hello from SMSBridge 🌍";

    [Theory]
    [InlineData(false, null, "SMSBridge", "0")]
    [InlineData(true, "MyBrand", "MyBrand", "1")]
    public async Task Send_PostsJsonCredentialsAndFields(bool forceDnd, string? from, string sender, string forcednd)
    {
        using var handler = new MockHttpMessageHandler();
        string? auth = null, mediaType = null, body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            auth = request.Headers.Authorization?.ToString();
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(MultiTexterResponseMapperTests.Accepted) };
        });

        var result = await Create(handler, forceDnd).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = from });

        auth.Should().BeNull();
        mediaType.Should().Be("application/json");
        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should()
            .BeEquivalentTo("email", "password", "message", "sender_name", "recipients", "forcednd");
        root.GetProperty("email").GetString().Should().Be(Email);
        root.GetProperty("password").GetString().Should().Be(Password);
        root.GetProperty("message").GetString().Should().Be(MessageBody);
        root.GetProperty("sender_name").GetString().Should().Be(sender);
        root.GetProperty("recipients").GetString().Should().Be("2348012345678");
        root.GetProperty("forcednd").GetString().Should().Be(forcednd);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("msg_61260671ab383");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, "application/json", """{"msg":"Invalid Email or Password","status":-2}""", false, false, "-2")]
    [InlineData(200, "text/html", "<html>private</html>", false, true, null)]
    [InlineData(429, "text/plain", "private", true, true, "429")]
    [InlineData(500, "text/plain", "private", true, true, "500")]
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
    [InlineData("08012345678", "Hi", null, "invalid_recipient")]
    [InlineData("2348012345678,2348012345679", "Hi", null, "invalid_recipient")]
    [InlineData("+234 801 234 5678", "Hi", null, "invalid_recipient")]
    [InlineData(Recipient, "Hi", "TwelveChars1", "invalid_sender")]
    [InlineData(Recipient, "Hi", " MyApp", "invalid_sender")]
    [InlineData(Recipient, " ", null, "invalid_message")]
    public async Task Send_InvalidInputDoesNotSend(string to, string body, string? from, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage { To = to, Body = body, From = from });
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(null, Password, "SMSBridge")]
    [InlineData("not-an-email", Password, "SMSBridge")]
    [InlineData(Email, null, "SMSBridge")]
    [InlineData(Email, " ", "SMSBridge")]
    [InlineData(Email, Password, null)]
    [InlineData(Email, Password, "TwelveChars1")]
    [InlineData(Email, Password, "SMSBridge ")]
    public void Registration_RejectsInvalidSettings(string? email, string? password, string? sender)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "mt");
        var act = () => builder.UseMultiTexter("mt", o => { o.Email = email; o.Password = password; o.SenderName = sender; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesProviderAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "mt";
            o.Providers["mt"] = new SmsProviderOptions { Type = SmsProviderType.MultiTexter };
        }).UseMultiTexter("mt", o => { o.Email = Email; o.Password = Password; o.SenderName = "SMSBridge"; });
        using var sp = services.BuildServiceProvider();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.MultiTexter);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.MultiTexter");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        // The password travels in the body; a redirect must not repost it elsewhere.
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task Registration_FromConfigurationSendsForcedDnd()
    {
        using var handler = new MockHttpMessageHandler();
        string? body = null;
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(MultiTexterResponseMapperTests.Accepted) };
        });
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "mt",
            ["SmsBridge:Providers:mt:Type"] = "MultiTexter",
            ["SmsBridge:Providers:mt:Email"] = Email,
            ["SmsBridge:Providers:mt:Password"] = Password,
            ["SmsBridge:Providers:mt:SenderName"] = "SMSBridge",
            ["SmsBridge:Providers:mt:ForceDndDelivery"] = "true"
        }).Build();
        var services = new ServiceCollection();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge.MultiTexter").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(Message());
        result.Success.Should().BeTrue();
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("forcednd").GetString().Should().Be("1");
    }

    [Theory]
    [InlineData(200, """{"msg":"fixture-password +2348012345678 private body","status":-2}""", false)]
    [InlineData(503, "fixture-password private body", true)]
    public async Task SendAsync_RegisteredClientKeepsSecretsOutOfLogsAndSuppressesUnsafeFailover(
        int httpStatus, string body, bool ambiguous)
    {
        using var primary = new MockHttpMessageHandler();
        using var fallback = new MockHttpMessageHandler();
        primary.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)httpStatus, "application/json", body);

        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddSmsBridge(o =>
            {
                o.DefaultProvider = "mt";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("mt", new SmsProviderOptions { Type = SmsProviderType.MultiTexter });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseMultiTexter("mt", o => { o.Email = Email; o.Password = Password; o.SenderName = "SMSBridge"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.MultiTexter").ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt").ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var result = await provider.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("mt");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        capture.Entries.Should().NotBeEmpty();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain("fixture-password");
        logs.Should().NotContain(Email);
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
    }

    private static SmsMessage Message() => new() { To = Recipient, Body = "Hello" };

    private static MultiTexterSmsProvider Create(MockHttpMessageHandler handler, bool forceDnd = false)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.MultiTexter").Returns(handler.ToHttpClient());
        return new MultiTexterSmsProvider("mt", new MultiTexterOptions
        { Email = Email, Password = Password, SenderName = "SMSBridge", ForceDndDelivery = forceDnd }, factory);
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
