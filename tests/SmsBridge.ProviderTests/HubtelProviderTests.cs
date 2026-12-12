using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.Hubtel;

namespace SmsBridge.ProviderTests;

public sealed class HubtelProviderTests
{
    private const string Key = "fixture+&= key";
    private const string Recipient = "+233241234567";
    private const string MessageBody = "Hello & goodbye 🌍";
    private const string Endpoint = "https://devp-sms03726-api.hubtel.com/v1/messages/send";

    [Theory]
    [InlineData(null, "MyApp")]
    [InlineData("Override", "Override")]
    public async Task Send_UsesEncodedQuickSendQuery(string? from, string sender)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Get, Endpoint + "*").Respond(request =>
        {
            request.RequestUri!.Query.Should().Be("?clientid=id%26%2B&clientsecret=secret%3D%20%3F&from=" + sender +
                "&to=233501431586&content=Hello%20%26%20%2B%20%3F%20%F0%9F%8C%8D");
            request.Headers.Authorization.Should().BeNull();
            request.Content.Should().BeNull();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(HubtelResponseMapperTests.Accepted) };
        });
        var result = await Create(handler).SendAsync(new SmsMessage
        { To = "+233501431586", Body = "Hello & + ? 🌍", From = from });
        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, "not json", false, true)]
    [InlineData(401, "private secret", false, false)]
    [InlineData(429, "not json", true, true)]
    [InlineData(500, "not json", true, true)]
    public async Task Send_HandlesMalformedAndHttpFailures(int status, string body, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Get, Endpoint + "*").Respond((HttpStatusCode)status, "application/json", body);
        var result = await Create(handler).SendAsync(new SmsMessage { To = "+233501431586", Body = "Hello" });
        result.Success.Should().BeFalse();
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
        var result = await Create(handler).SendAsync(new SmsMessage { To = "+233501431586", Body = "Hello" });
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().Be(!dns);
    }

    [Fact]
    public async Task Send_PropagatesCallerCancellation()
    {
        using var handler = new MockHttpMessageHandler();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var act = () => Create(handler).SendAsync(new SmsMessage { To = "+233501431586", Body = "Hello" }, cancellation.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData(null, "secret", "MyApp", "https://sms.hubtel.com")]
    [InlineData("id", null, "MyApp", "https://sms.hubtel.com")]
    [InlineData("id", "secret", "TwelveChars!", "https://sms.hubtel.com")]
    [InlineData("id", "secret", " ", "https://sms.hubtel.com")]
    [InlineData("id", "secret", "MyApp", "http://sms.hubtel.com")]
    [InlineData("id", "secret", "MyApp", "https://user:pass@sms.hubtel.com")]
    [InlineData("id", "secret", "MyApp", "https://sms.hubtel.com/?key=x")]
    public void Registration_RejectsInvalidSettings(string? id, string? secret, string sender, string url)
    {
        var builder = new ServiceCollection().AddSmsBridge(o => o.DefaultProvider = "ghana");
        var act = () => builder.UseHubtel("ghana", o =>
        { o.ClientId = id; o.ClientSecret = secret; o.From = sender; o.BaseUrl = url; });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void Registration_ResolvesClientAndDisablesRedirects()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "ghana";
            o.Providers["ghana"] = new SmsProviderOptions { Type = SmsProviderType.Hubtel };
        }).UseHubtel("ghana", o => { o.ClientId = "id"; o.ClientSecret = "secret"; o.From = "MyApp"; });
        using var sp = services.BuildServiceProvider();
        sp.GetRequiredService<ISmsClient>().Should().NotBeNull();
        sp.GetServices<ISmsProvider>().Should().ContainSingle().Which.Type.Should().Be(SmsProviderType.Hubtel);
        var handler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("SmsBridge.Hubtel");
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Theory]
    [InlineData(200, null, false, true)]
    [InlineData(401, "401", false, false)]
    [InlineData(408, "408", true, true)]
    [InlineData(429, "429", true, true)]
    [InlineData(500, "500", true, true)]
    [InlineData(503, "503", true, true)]
    public async Task Send_UnreadableCharsetPreservesHttpClassification(
        int httpStatus, string? errorCode, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.When("*").Respond(_ =>
        {
            var content = new StringContent(HubtelResponseMapperTests.Accepted);
            content.Headers.ContentType!.CharSet = "not-a-real-charset";
            return new HttpResponseMessage((HttpStatusCode)httpStatus) { Content = content };
        });
        var result = await Create(handler).SendAsync(new SmsMessage { To = "+233501431586", Body = "Hello" });
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(errorCode);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
    }

    [Fact]
    public async Task Send_TimeoutIsTransientAndUncertain()
    {
        using var handler = new MockHttpMessageHandler();
        handler.When("*").Throw(new TaskCanceledException());
        var result = await Create(handler).SendAsync(new SmsMessage { To = "+233501431586", Body = "Hello" });
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Fact]
    public async Task Send_InvalidSenderOverrideDoesNotSend()
    {
        using var handler = new MockHttpMessageHandler();
        var result = await Create(handler).SendAsync(new SmsMessage
        { To = "+233501431586", Body = "Hello", From = "TwelveChars!" });
        result.ErrorCode.Should().Be("invalid_sender");
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(200, """{"status":1,"statusDescription":"fixture+&= key +233241234567 private body"}""", false)]
    [InlineData(429, """{"message":"fixture+&= key +233241234567 private body"}""", true)]
    public async Task SendAsync_RegisteredClientSuppressesSensitiveLogsAndDoesNotFailOver(
        int httpStatus, string json, bool ambiguous)
    {
        using var primary = new MockHttpMessageHandler();
        using var fallback = new MockHttpMessageHandler();
        primary.Expect(HttpMethod.Get, Endpoint + "*")
            .Respond((HttpStatusCode)httpStatus, "application/json", json);

        using var capture = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddSmsBridge(o =>
            {
                o.DefaultProvider = "hubtel";
                o.EnableFailover = true;
                o.FailoverProvider = "fallback";
                o.Providers.Add("hubtel", new SmsProviderOptions { Type = SmsProviderType.Hubtel });
                o.Providers.Add("fallback", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseHubtel("hubtel", o => { o.ClientId = "fixture-id"; o.ClientSecret = Key; o.From = "MyApp"; })
            .UseTextbelt("fallback", o => o.ApiKey = "fallback-fixture");
        services.AddHttpClient("SmsBridge.Hubtel")
            .ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient("SmsBridge.Textbelt")
            .ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<ISmsClient>();
        var result = await client.SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Provider.Should().Be("hubtel");
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.IsTransientFailure.Should().Be(ambiguous);
        primary.VerifyNoOutstandingExpectation();
        capture.Entries.Should().NotBeEmpty();
        var logs = string.Join("\n", capture.Entries);
        logs.Should().NotContain(Key);
        logs.Should().NotContain(Uri.EscapeDataString(Key));
        logs.Should().NotContain(Recipient);
        logs.Should().NotContain(MessageBody);
        logs.Should().NotContain("private body");
        logs.Should().NotContain("System.Net.Http.HttpClient.SmsBridge.Hubtel");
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

    [Fact]
    public async Task Registration_CustomBaseUrlIsUsedForSend()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Get, "https://sms.hubtel.com/v1/messages/send*")
            .Respond("application/json", HubtelResponseMapperTests.Accepted);
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "ghana";
            o.Providers["ghana"] = new SmsProviderOptions { Type = SmsProviderType.Hubtel };
        }).UseHubtel("ghana", o =>
        { o.ClientId = "id"; o.ClientSecret = "secret"; o.From = "MyApp"; o.BaseUrl = "https://sms.hubtel.com/"; });
        services.AddHttpClient("SmsBridge.Hubtel").ConfigurePrimaryHttpMessageHandler(() => handler);
        using var sp = services.BuildServiceProvider();
        var result = await sp.GetRequiredService<ISmsClient>().SendAsync(new SmsMessage { To = "+233501431586", Body = "Hello" });
        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    private static HubtelSmsProvider Create(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Hubtel").Returns(handler.ToHttpClient());
        return new HubtelSmsProvider("ghana", new HubtelOptions
        { ClientId = "id&+", ClientSecret = "secret= ?", From = "MyApp" }, factory);
    }
}
