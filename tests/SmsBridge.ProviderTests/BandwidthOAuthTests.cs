using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.Bandwidth;

namespace SmsBridge.ProviderTests;

public sealed class BandwidthOAuthTests
{
    [Fact]
    public async Task TokenIsReusedAndRenewedTenSecondsBeforeExpiry()
    {
        var clock = new ManualTimeProvider();
        using var tokens = new FixtureHandler((_, call, _) => Task.FromResult(Token("token-" + call)));
        var usedTokens = new List<string?>();
        using var messages = new FixtureHandler((request, _, _) =>
        {
            usedTokens.Add(request.Headers.Authorization?.Parameter);
            return Task.FromResult(Accepted());
        });
        using var provider = CreateProvider(tokens, messages, clock);

        (await Send(provider)).Success.Should().BeTrue();
        clock.Advance(TimeSpan.FromSeconds(3589));
        (await Send(provider)).Success.Should().BeTrue();
        clock.Advance(TimeSpan.FromSeconds(1));
        (await Send(provider)).Success.Should().BeTrue();

        tokens.Calls.Should().Be(2);
        usedTokens.Should().Equal("token-1", "token-1", "token-2");
    }

    [Fact]
    public async Task ConcurrentSendsShareOneTokenAcquisition()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var tokens = new FixtureHandler(async (_, _, cancellation) =>
        {
            entered.TrySetResult();
            await release.Task.WaitAsync(cancellation);
            return Token("shared-token");
        });
        using var messages = new FixtureHandler((_, _, _) => Task.FromResult(Accepted()));
        using var provider = CreateProvider(tokens, messages);

        var sends = Enumerable.Range(0, 20).Select(_ => Send(provider)).ToArray();
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        release.SetResult();
        var results = await Task.WhenAll(sends);

        results.Should().OnlyContain(result => result.Success);
        tokens.Calls.Should().Be(1);
        messages.Calls.Should().Be(20);
    }

    [Fact]
    public async Task CancelledWaiterDoesNotCancelAnotherSendOrPoisonCache()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var tokens = new FixtureHandler(async (_, _, cancellation) =>
        {
            entered.TrySetResult();
            await release.Task.WaitAsync(cancellation);
            return Token("shared-token");
        });
        using var messages = new FixtureHandler((_, _, _) => Task.FromResult(Accepted()));
        using var provider = CreateProvider(tokens, messages);
        var first = Send(provider);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var cancellation = new CancellationTokenSource();
        var waiter = Send(provider, cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiter);
        release.SetResult();

        (await first).Success.Should().BeTrue();
        (await Send(provider)).Success.Should().BeTrue();
        tokens.Calls.Should().Be(1);
        messages.Calls.Should().Be(2);
    }

    [Fact]
    public async Task RefreshFailureDoesNotUseExpiredTokenAndNextCallCanRecover()
    {
        var clock = new ManualTimeProvider();
        using var tokens = new FixtureHandler((_, call, _) => Task.FromResult(call == 2
            ? Response(503, "private-client-secret") : Token("token-" + call, 60)));
        using var messages = new FixtureHandler((_, _, _) => Task.FromResult(Accepted()));
        using var provider = CreateProvider(tokens, messages, clock);
        (await Send(provider)).Success.Should().BeTrue();
        clock.Advance(TimeSpan.FromSeconds(60));

        var failed = await Send(provider);
        failed.Success.Should().BeFalse();
        failed.IsTransientFailure.Should().BeTrue();
        failed.MayHaveBeenAccepted.Should().BeFalse();
        messages.Calls.Should().Be(1);

        (await Send(provider)).Success.Should().BeTrue();
        tokens.Calls.Should().Be(3);
        messages.Calls.Should().Be(2);
    }

    [Fact]
    public async Task Message401InvalidatesTokenForNextSendWithoutReplayingCurrentMessage()
    {
        using var tokens = new FixtureHandler((_, call, _) => Task.FromResult(Token("token-" + call)));
        using var messages = new FixtureHandler((_, call, _) => Task.FromResult(call == 1
            ? Response(401, "{}") : Accepted()));
        using var provider = CreateProvider(tokens, messages);

        var failed = await Send(provider);
        failed.ErrorCode.Should().Be("401");
        messages.Calls.Should().Be(1);
        tokens.Calls.Should().Be(1);
        (await Send(provider)).Success.Should().BeTrue();
        messages.Calls.Should().Be(2);
        tokens.Calls.Should().Be(2);
    }

    [Theory]
    [InlineData(400, "private-client-secret", "oauth_400", false)]
    [InlineData(401, "private-client-secret", "oauth_401", false)]
    [InlineData(403, "private-client-secret", "oauth_403", false)]
    [InlineData(302, "private-client-secret", "oauth_302", false)]
    [InlineData(408, "private-client-secret", "oauth_408", true)]
    [InlineData(429, "private-client-secret", "oauth_429", true)]
    [InlineData(500, "private-client-secret", "oauth_500", true)]
    [InlineData(503, "private-client-secret", "oauth_503", true)]
    [InlineData(200, "<html>private-client-secret</html>", "oauth_invalid_response", true)]
    [InlineData(200, "null", "oauth_invalid_response", true)]
    [InlineData(200, "[]", "oauth_invalid_response", true)]
    [InlineData(200, "{}", "oauth_invalid_response", true)]
    [InlineData(200, """{"access_token":"","token_type":"Bearer","expires_in":3600}""", "oauth_invalid_response", true)]
    [InlineData(200, """{"access_token":"token\r\nInjected","token_type":"Bearer","expires_in":3600}""", "oauth_invalid_response", true)]
    [InlineData(200, """{"access_token":"=token","token_type":"Bearer","expires_in":3600}""", "oauth_invalid_response", true)]
    [InlineData(200, """{"access_token":"token","token_type":"Basic","expires_in":3600}""", "oauth_invalid_response", true)]
    [InlineData(200, """{"access_token":"token","token_type":"Bearer","expires_in":"3600"}""", "oauth_invalid_response", true)]
    [InlineData(200, """{"access_token":"token","token_type":"Bearer","expires_in":null}""", "oauth_invalid_response", true)]
    [InlineData(200, """{"access_token":"token","token_type":"Bearer","expires_in":0}""", "oauth_invalid_response", true)]
    [InlineData(200, """{"access_token":"token","token_type":"Bearer","expires_in":10}""", "oauth_invalid_response", true)]
    [InlineData(200, """{"access_token":"token","token_type":"Bearer","expires_in":1e30}""", "oauth_invalid_response", true)]
    public async Task TokenFailuresNeverSubmitSmsOrExposeResponse(int status, string body, string code, bool transient)
    {
        using var tokens = new FixtureHandler((_, _, _) => Task.FromResult(Response(status, body)));
        using var messages = new FixtureHandler((_, _, _) => Task.FromResult(Accepted()));
        using var provider = CreateProvider(tokens, messages);

        var result = await Send(provider);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("private-client-secret");
        result.ErrorMessage.Should().NotContain("+15552223333");
        messages.Calls.Should().Be(0);
        tokens.Calls.Should().Be(1);
    }

    [Theory]
    [InlineData(false, "oauth_http_failure")]
    [InlineData(true, "oauth_timeout")]
    public async Task TokenTransportFailureIsSafeForFailover(bool timeout, string code)
    {
        using var tokens = new FixtureHandler((_, _, _) => Task.FromException<HttpResponseMessage>(timeout
            ? new TaskCanceledException("private-client-secret") : new HttpRequestException("private-client-secret")));
        using var messages = new FixtureHandler((_, _, _) => Task.FromResult(Accepted()));
        using var provider = CreateProvider(tokens, messages);

        var result = await Send(provider);

        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ErrorMessage.Should().NotContain("private-client-secret");
        messages.Calls.Should().Be(0);
    }

    [Fact]
    public async Task CallerCancellationDuringTokenAcquisitionPropagatesAndDoesNotSubmitSms()
    {
        using var cancellation = new CancellationTokenSource();
        using var tokens = new FixtureHandler((_, _, ct) =>
        {
            cancellation.Cancel();
            return Task.FromCanceled<HttpResponseMessage>(ct);
        });
        using var messages = new FixtureHandler((_, _, _) => Task.FromResult(Accepted()));
        using var provider = CreateProvider(tokens, messages);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Send(provider, cancellation.Token));
        messages.Calls.Should().Be(0);
    }

    [Fact]
    public async Task TokenLifetimeIncludesAcquisitionLatency()
    {
        var clock = new ManualTimeProvider();
        using var tokens = new FixtureHandler((_, _, _) =>
        {
            clock.Advance(TimeSpan.FromSeconds(51));
            return Task.FromResult(Token("stale-token", 60));
        });
        using var messages = new FixtureHandler((_, _, _) => Task.FromResult(Accepted()));
        using var provider = CreateProvider(tokens, messages, clock);

        (await Send(provider)).ErrorCode.Should().Be("oauth_invalid_response");
        messages.Calls.Should().Be(0);
    }

    [Fact]
    public async Task SeparateProvidersDoNotShareCachedTokens()
    {
        using var tokens = new FixtureHandler((_, call, _) => Task.FromResult(Token("token-" + call)));
        var usedTokens = new List<string?>();
        using var messages = new FixtureHandler((request, _, _) =>
        {
            usedTokens.Add(request.Headers.Authorization?.Parameter);
            return Task.FromResult(Accepted());
        });
        using var first = CreateProvider(tokens, messages, clientId: "first-client");
        using var second = CreateProvider(tokens, messages, clientId: "second-client");

        (await Send(first)).Success.Should().BeTrue();
        (await Send(second)).Success.Should().BeTrue();
        (await Send(first)).Success.Should().BeTrue();

        tokens.Calls.Should().Be(2);
        usedTokens.Should().Equal("token-1", "token-2", "token-1");
    }

    [Fact]
    public void LegacyUsernameAndPasswordConfigurationFailsWithMigrationGuidance()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "bandwidth",
            ["SmsBridge:Providers:bandwidth:Type"] = "Bandwidth",
            ["SmsBridge:Providers:bandwidth:AccountId"] = "9900000",
            ["SmsBridge:Providers:bandwidth:Username"] = "legacy-user",
            ["SmsBridge:Providers:bandwidth:Password"] = "private-client-secret",
            ["SmsBridge:Providers:bandwidth:ApplicationId"] = "application-fixture",
            ["SmsBridge:Providers:bandwidth:From"] = "+15551113333"
        }).Build();
        var act = () => services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        act.Should().Throw<SmsBridgeException>().WithMessage("*OAuth client ID*");
    }

    private static BandwidthSmsProvider CreateProvider(HttpMessageHandler tokens, HttpMessageHandler messages,
        TimeProvider? timeProvider = null, string clientId = "client-fixture")
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Bandwidth.OAuth").Returns(_ => new HttpClient(tokens, disposeHandler: false));
        factory.CreateClient("SmsBridge.Bandwidth").Returns(_ => new HttpClient(messages, disposeHandler: false));
        return new BandwidthSmsProvider("bandwidth", new BandwidthOptions
        {
            AccountId = "9900000", ClientId = clientId, ClientSecret = "private-client-secret",
            ApplicationId = "application-fixture", From = "+15551113333"
        }, factory, timeProvider);
    }

    private static Task<SmsSendResult> Send(ISmsProvider provider, CancellationToken cancellation = default) =>
        provider.SendAsync(new SmsMessage { To = "+15552223333", Body = "Private SMS" }, cancellation);

    private static HttpResponseMessage Token(string value, int expires = 3600) => Response(200,
        $$"""{"access_token":"{{value}}","token_type":"Bearer","expires_in":{{expires}}}""");
    private static HttpResponseMessage Accepted() => Response(202, """{"id":"message-fixture"}""");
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
}
