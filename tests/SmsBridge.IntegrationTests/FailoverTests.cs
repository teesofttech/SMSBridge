using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Internal.Http;
using SmsBridge.Options;

namespace SmsBridge.IntegrationTests;

public sealed class FailoverTests
{
    private static IServiceCollection BaseServices() =>
        new ServiceCollection().AddLogging();

    private static SmsBridgeBuilder ConfigureBothProviders(
        IServiceCollection services,
        Action<SmsBridgeOptions>? extra = null) =>
        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "twilio";
                opts.EnableFailover = true;
                opts.FailoverProvider = "vonage";
                opts.Providers["twilio"] = new SmsProviderOptions { Type = SmsProviderType.Twilio };
                opts.Providers["vonage"] = new SmsProviderOptions { Type = SmsProviderType.Vonage };
                extra?.Invoke(opts);
            })
            .UseTwilio("twilio", o =>
            {
                o.AccountSid = "ACtest";
                o.AuthToken = "token";
                o.From = "+15551234567";
            })
            .UseVonage("vonage", o =>
            {
                o.ApiKey = "key";
                o.ApiSecret = "secret";
                o.From = "MyApp";
            });

    [Theory]
    [InlineData("twilio")]
    [InlineData("TWILIO")]
    public void SmsClient_FailsToResolve_WhenFailoverMatchesDefaultProvider(string failoverProvider)
    {
        var services = BaseServices();
        services.AddSmsBridge(options =>
            {
                options.DefaultProvider = "twilio";
                options.EnableFailover = true;
                options.FailoverProvider = failoverProvider;
                options.Providers["twilio"] = new SmsProviderOptions { Type = SmsProviderType.Twilio };
            })
            .UseTwilio("twilio", options =>
            {
                options.AccountSid = "ACtest";
                options.AuthToken = "token";
                options.From = "+15551234567";
            });
        using var serviceProvider = services.BuildServiceProvider();

        var act = () => serviceProvider.GetRequiredService<ISmsClient>();

        act.Should().Throw<OptionsValidationException>()
            .WithMessage("*different provider*");
    }

    [Fact]
    public async Task SmsClient_DoesNotFailOver_WhenPrimaryMayHaveAcceptedMessage()
    {
        var twilioMock = new MockHttpMessageHandler();
        twilioMock.When("https://api.twilio.com/*")
            .Respond(HttpStatusCode.ServiceUnavailable, "application/json", "{}");

        var vonageMock = new MockHttpMessageHandler();
        var vonageRequest = vonageMock.When("https://rest.nexmo.com/sms/json")
            .Respond("application/json", """{"messages":[{"status":"0","message-id":"V999"}]}""");

        var services = BaseServices();
        services.AddHttpClient(HttpClientNames.Twilio)
            .ConfigurePrimaryHttpMessageHandler(() => twilioMock);
        services.AddHttpClient(HttpClientNames.Vonage)
            .ConfigurePrimaryHttpMessageHandler(() => vonageMock);

        ConfigureBothProviders(services);

        var sp = services.BuildServiceProvider();
        var client = sp.GetRequiredService<ISmsClient>();

        var result = await client.SendAsync(new SmsMessage { To = "+447700900001", Body = "Test" });

        result.Success.Should().BeFalse();
        result.Provider.Should().Be("twilio");
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
        vonageMock.GetMatchCount(vonageRequest).Should().Be(0);
    }

    [Fact]
    public async Task SmsClient_FailsOverToVonage_WhenTwilioIsRateLimited()
    {
        var twilioMock = new MockHttpMessageHandler();
        twilioMock.When("https://api.twilio.com/*")
            .Respond(HttpStatusCode.TooManyRequests, "application/json", "{}");

        var vonageMock = new MockHttpMessageHandler();
        vonageMock.When("https://rest.nexmo.com/sms/json")
            .Respond("application/json", """{"messages":[{"status":"0","message-id":"V999"}]}""");

        var services = BaseServices();
        services.AddHttpClient(HttpClientNames.Twilio)
            .ConfigurePrimaryHttpMessageHandler(() => twilioMock);
        services.AddHttpClient(HttpClientNames.Vonage)
            .ConfigurePrimaryHttpMessageHandler(() => vonageMock);

        ConfigureBothProviders(services);

        var sp = services.BuildServiceProvider();
        var client = sp.GetRequiredService<ISmsClient>();

        var result = await client.SendAsync(new SmsMessage { To = "+447700900001", Body = "Test" });

        result.Success.Should().BeTrue();
        result.Provider.Should().Be("vonage");
    }

    [Fact]
    public async Task SmsClient_DoesNotFailOver_WhenErrorIsNotTransient()
    {
        var twilioMock = new MockHttpMessageHandler();
        twilioMock.When("https://api.twilio.com/*")
            .Respond(HttpStatusCode.BadRequest,
                "application/json",
                """{"code":21211,"message":"Invalid number"}""");

        var services = BaseServices();
        services.AddHttpClient(HttpClientNames.Twilio)
            .ConfigurePrimaryHttpMessageHandler(() => twilioMock);

        ConfigureBothProviders(services);

        var sp = services.BuildServiceProvider();
        var client = sp.GetRequiredService<ISmsClient>();

        var result = await client.SendAsync(new SmsMessage { To = "invalid", Body = "Hi" });

        result.Success.Should().BeFalse();
        result.Provider.Should().Be("twilio");
    }

    [Theory]
    [InlineData(HttpRequestError.NameResolutionError, true)]
    [InlineData(HttpRequestError.ResponseEnded, false)]
    public async Task SmsClient_FailsOverOnlyWhenTransportErrorPrecedesSubmission(
        HttpRequestError error, bool shouldFailOver)
    {
        using var primary = new FailingHttpMessageHandler(error);
        using var fallback = new MockHttpMessageHandler();
        var fallbackRequest = fallback.When(HttpMethod.Post, "https://sms.esmsafrica.io/api/messages/send")
            .Respond("application/json", """{"id":"test_message","status":"queued"}""");

        var services = BaseServices();
        services.AddSmsBridge(options =>
            {
                options.DefaultProvider = "sendexa";
                options.EnableFailover = true;
                options.FailoverProvider = "esms";
                options.Providers["sendexa"] = new SmsProviderOptions { Type = SmsProviderType.Sendexa };
                options.Providers["esms"] = new SmsProviderOptions { Type = SmsProviderType.EsmsAfrica };
            })
            .UseSendexa("sendexa", options =>
            {
                options.AuthToken = "fixture";
                options.From = "SmsBridge";
            })
            .UseEsmsAfrica("esms", options => options.ApiKey = "fixture");
        services.AddHttpClient(HttpClientNames.Sendexa).ConfigurePrimaryHttpMessageHandler(() => primary);
        services.AddHttpClient(HttpClientNames.EsmsAfrica).ConfigurePrimaryHttpMessageHandler(() => fallback);

        using var serviceProvider = services.BuildServiceProvider();
        var result = await serviceProvider.GetRequiredService<ISmsClient>()
            .SendAsync(new SmsMessage { To = "+233555539152", Body = "Test" });

        result.Success.Should().Be(shouldFailOver);
        result.Provider.Should().Be(shouldFailOver ? "esms" : "sendexa");
        result.MayHaveBeenAccepted.Should().Be(!shouldFailOver);
        fallback.GetMatchCount(fallbackRequest).Should().Be(shouldFailOver ? 1 : 0);
    }

    private sealed class FailingHttpMessageHandler(HttpRequestError error) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException(error));
    }

    [Fact]
    public async Task SmsClient_DoesNotFailOver_WhenExplicitProviderRequested()
    {
        var twilioMock = new MockHttpMessageHandler();
        twilioMock.When("https://api.twilio.com/*")
            .Respond(HttpStatusCode.ServiceUnavailable, "application/json", "{}");

        var services = BaseServices();
        services.AddHttpClient(HttpClientNames.Twilio)
            .ConfigurePrimaryHttpMessageHandler(() => twilioMock);

        // Change default to vonage so explicit "twilio" overrides it
        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "vonage";
                opts.EnableFailover = true;
                opts.FailoverProvider = "twilio";
                opts.Providers["twilio"] = new SmsProviderOptions { Type = SmsProviderType.Twilio };
                opts.Providers["vonage"] = new SmsProviderOptions { Type = SmsProviderType.Vonage };
            })
            .UseTwilio("twilio", o =>
            {
                o.AccountSid = "ACtest";
                o.AuthToken = "token";
                o.From = "+15551234567";
            })
            .UseVonage("vonage", o =>
            {
                o.ApiKey = "key";
                o.ApiSecret = "secret";
                o.From = "MyApp";
            });

        var sp = services.BuildServiceProvider();
        var client = sp.GetRequiredService<ISmsClient>();

        // Explicitly request twilio — transient failure should NOT cause failover
        var result = await client.SendAsync(new SmsMessage
        {
            To = "+447700900001",
            Body = "Hi",
            Provider = "twilio"
        });

        result.Success.Should().BeFalse();
        result.Provider.Should().Be("twilio");
    }
}
