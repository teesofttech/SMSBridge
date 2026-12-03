using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.Bandwidth;

namespace SmsBridge.ProviderTests;

public sealed class BandwidthProviderTests
{
    private const string Endpoint = "https://messaging.bandwidth.com/api/v2/users/9900000/messages";
    private const string Recipient = "+15552223333";
    private const string Sender = "+15551113333";
    private const string Application = "93de2206-9669-4e07-948d-329f4b722ee2";

    [Theory]
    [InlineData(null, Sender)]
    [InlineData("+15554443333", "+15554443333")]
    [InlineData(" ", Sender)]
    public async Task SendAsync_UsesDocumentedJsonAndBearerAuthentication(string? from, string expectedSender)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            request.RequestUri!.Query.Should().BeEmpty();
            request.Headers.Authorization!.Scheme.Should().Be("Bearer");
            request.Headers.Authorization.Parameter.Should().Be("token-fixture");
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            request.Headers.Accept.ToString().Should().Be("application/json");
            var payload = JsonNode.Parse(await request.Content.ReadAsStringAsync());
            var expected = new JsonObject
            {
                ["from"] = expectedSender,
                ["to"] = new JsonArray(JsonValue.Create(Recipient)),
                ["text"] = "Hello & goodbye 🌍",
                ["applicationId"] = Application
            };
            JsonNode.DeepEquals(payload, expected).Should().BeTrue();
            return new HttpResponseMessage(HttpStatusCode.Accepted)
            {
                Content = new StringContent("""{"id":"1589228074636lm4k2je7j7jklbn2"}""")
            };
        });

        var result = await CreateProvider(handler).SendAsync(new SmsMessage
        {
            To = Recipient, Body = "Hello & goodbye 🌍", From = from
        });
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("1589228074636lm4k2je7j7jklbn2");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(202, "<html>unexpected</html>", null, false, true)]
    [InlineData(202, """{"id":null}""", null, false, true)]
    [InlineData(200, """{"id":"message-123"}""", null, false, true)]
    [InlineData(400, """{"type":"error","description":"fixture:clientSecret +15552223333"}""", "400", false, false)]
    [InlineData(401, "{}", "401", false, false)]
    [InlineData(403, "{}", "403", false, false)]
    [InlineData(404, "{}", "404", false, false)]
    [InlineData(415, "{}", "415", false, false)]
    [InlineData(429, "{}", "429", true, true)]
    [InlineData(408, "{}", "408", true, true)]
    [InlineData(500, "{}", "500", true, true)]
    [InlineData(503, "{}", "503", true, true)]
    public async Task SendAsync_HandlesFailuresWithoutLeakingData(int status, string body,
        string? errorCode, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, "application/json", body);

        var result = await CreateProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = "private-message" });
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(errorCode);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("fixture:clientSecret").And.NotContain(Recipient).And.NotContain("private-message");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("5552223333", null, "invalid_recipient")]
    [InlineData("+05552223333", null, "invalid_recipient")]
    [InlineData("+1555222333x", null, "invalid_recipient")]
    [InlineData("+1234567890123456", null, "invalid_recipient")]
    [InlineData(Recipient, "MyApp", "invalid_sender")]
    public async Task SendAsync_RejectsInvalidTelephoneNumbersLocally(string to, string? from, string code)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await CreateProvider(handler).SendAsync(new SmsMessage { To = to, Body = "Hi", From = from });
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(2048, true)]
    [InlineData(2049, false)]
    public async Task SendAsync_EnforcesTextLimit(int characters, bool accepted)
    {
        using var handler = new MockHttpMessageHandler();
        if (accepted)
            handler.Expect(HttpMethod.Post, Endpoint).Respond(HttpStatusCode.Accepted, "application/json", """{"id":"message-123"}""");
        var result = await CreateProvider(handler).SendAsync(new SmsMessage
        {
            To = Recipient, Body = new string('a', characters)
        });
        result.Success.Should().Be(accepted);
        if (!accepted)
            result.ErrorCode.Should().Be("invalid_message");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_TimeoutIsAmbiguous()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint).Throw(new TaskCanceledException());
        var result = await CreateProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = "Hi" });
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Fact]
    public void UseBandwidth_RegistersNamedProvider()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
        {
            o.DefaultProvider = "bandwidth";
            o.Providers.Add("bandwidth", new SmsProviderOptions { Type = SmsProviderType.Bandwidth });
        }).UseBandwidth("bandwidth", Configure);
        using var provider = services.BuildServiceProvider();
        var adapter = provider.GetServices<ISmsProvider>().Should().ContainSingle().Which;
        adapter.Name.Should().Be("bandwidth");
        adapter.Type.Should().Be(SmsProviderType.Bandwidth);
    }

    [Theory]
    [InlineData(null, "user", "clientSecret", "app", Sender)]
    [InlineData("..", "user", "clientSecret", "app", Sender)]
    [InlineData("990000", "user", "clientSecret", "app", Sender)]
    [InlineData("99000000", "user", "clientSecret", "app", Sender)]
    [InlineData("990000x", "user", "clientSecret", "app", Sender)]
    [InlineData("9900000", null, "clientSecret", "app", Sender)]
    [InlineData("9900000", "user:name", "clientSecret", "app", Sender)]
    [InlineData("9900000", "user", null, "app", Sender)]
    [InlineData("9900000", "user", "clientSecret", null, Sender)]
    [InlineData("9900000", "user", "clientSecret", "app", "MyApp")]
    public void UseBandwidth_RejectsInvalidConfiguration(string? accountId, string? clientId,
        string? clientSecret, string? applicationId, string? from)
    {
        var services = new ServiceCollection();
        var builder = services.AddSmsBridge(o => o.DefaultProvider = "bandwidth");
        var act = () => builder.UseBandwidth("bandwidth", o =>
        {
            o.AccountId = accountId; o.ClientId = clientId; o.ClientSecret = clientSecret;
            o.ApplicationId = applicationId; o.From = from;
        });
        act.Should().Throw<SmsBridgeException>();
    }

    private static void Configure(BandwidthProviderConfig o)
    {
        o.AccountId = "9900000"; o.ClientId = "fixture-user"; o.ClientSecret = "fixture:clientSecret";
        o.ApplicationId = Application; o.From = Sender;
    }

    private static BandwidthSmsProvider CreateProvider(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Bandwidth").Returns(_ => handler.ToHttpClient());
        factory.CreateClient("SmsBridge.Bandwidth.OAuth").Returns(_ =>
        {
            var tokens = new MockHttpMessageHandler();
            tokens.When(HttpMethod.Post, "https://api.bandwidth.com/api/v1/oauth2/token")
                .Respond("application/json", """{"access_token":"token-fixture","token_type":"Bearer","expires_in":3600}""");
            return tokens.ToHttpClient();
        });
        return new BandwidthSmsProvider("bandwidth",
            new BandwidthOptions
            {
                AccountId = "9900000", ClientId = "fixture-user", ClientSecret = "fixture:clientSecret",
                ApplicationId = Application, From = Sender
            }, factory);
    }
}
