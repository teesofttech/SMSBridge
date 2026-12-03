using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.WigalFrog;

namespace SmsBridge.ProviderTests;

public sealed class WigalFrogSmsProviderTests
{
    private const string SendUrl = "https://frogapi.wigal.com.gh/api/v3/sms/send";
    private const string Recipient = "+233241234567";
    private const string MessageBody = "Hello & goodbye 🌍";

    [Theory]
    [InlineData("+233241234567", null, "MyApp")]
    [InlineData("233241234567", "Override", "Override")]
    [InlineData("0241234567", " ", "MyApp")]
    public async Task SendAsync_UsesDocumentedGeneralSendAndSubmittedReference(string recipient,
        string? from, string sender)
    {
        using var handler = new MockHttpMessageHandler();
        string? submittedId = null;
        handler.Expect(HttpMethod.Post, SendUrl).Respond(async request =>
        {
            request.RequestUri!.Query.Should().BeEmpty();
            request.Headers.GetValues("API-KEY").Should().ContainSingle().Which.Should().Be("fixture-key");
            request.Headers.GetValues("USERNAME").Should().ContainSingle().Which.Should().Be("fixture-user");
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            var payload = JsonNode.Parse(await request.Content.ReadAsStringAsync())!;
            submittedId = payload["destinations"]![0]!["msgid"]!.GetValue<string>();
            Guid.TryParseExact(submittedId, "N", out _).Should().BeTrue();
            var expected = new JsonObject
            {
                ["senderid"] = sender,
                ["destinations"] = new JsonArray(new JsonObject
                {
                    ["destination"] = "0241234567",
                    ["msgid"] = submittedId
                }),
                ["message"] = MessageBody,
                ["smstype"] = "text"
            };
            JsonNode.DeepEquals(payload, expected).Should().BeTrue();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"status":"ACCEPTD","message":"Message Accepted For Processing"}""")
            };
        });

        var result = await CreateProvider(handler).SendAsync(new SmsMessage
        {
            To = recipient, Body = MessageBody, From = from
        });
        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Queued);
        result.ProviderMessageId.Should().Be(submittedId);
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("+447700900001")]
    [InlineData("+23324123456")]
    [InlineData("024123456x")]
    [InlineData("")]
    public async Task SendAsync_RejectsUnsupportedRecipientLocally(string recipient)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await CreateProvider(handler).SendAsync(new SmsMessage { To = recipient, Body = MessageBody });
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("unsupported_destination_format");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        result.ProviderMessageId.Should().BeNull();
    }

    [Theory]
    [InlineData(400, """{"status":"INVALID_REQUEST","message":"fixture-key +233241234567"}""", "INVALID_REQUEST", false, false)]
    [InlineData(401, """{"status":"UNAUTHORIZED","message":"fixture-user"}""", "UNAUTHORIZED", false, false)]
    [InlineData(403, """{"status":"FORBIDDEN","message":"private body"}""", "FORBIDDEN", false, false)]
    [InlineData(404, """{"status":"SENDER_ID_NOT_FOUND","message":"private body","data":null}""", "SENDER_ID_NOT_FOUND", false, false)]
    [InlineData(500, """{"status":"ERROR","message":"private body"}""", "ERROR", true, true)]
    [InlineData(503, "{}", "503", true, true)]
    [InlineData(429, "{}", "429", true, false)]
    [InlineData(408, "{}", "408", true, true)]
    [InlineData(200, """{"status":"ERROR","message":"private body"}""", "ERROR", true, true)]
    [InlineData(200, """{"status":"ACCEPTD"}""", null, false, true)]
    [InlineData(200, """{"status":"DELIVRD","message":"unknown"}""", null, false, true)]
    [InlineData(200, """{"status":"INVALID_REQUEST","message":"contradictory"}""", null, false, true)]
    [InlineData(200, "<html>unexpected</html>", null, false, true)]
    [InlineData(401, """{"status":"ACCEPTD","message":"contradictory"}""", "401", false, false)]
    public async Task SendAsync_MapsRejectionOrUncertainOutcome(int httpStatus, string json, string? code,
        bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        string? submittedId = null;
        handler.Expect(HttpMethod.Post, SendUrl).Respond(async request =>
        {
            var payload = JsonNode.Parse(await request.Content!.ReadAsStringAsync())!;
            submittedId = payload["destinations"]![0]!["msgid"]!.GetValue<string>();
            return new HttpResponseMessage((HttpStatusCode)httpStatus) { Content = new StringContent(json) };
        });

        var result = await CreateProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ProviderMessageId.Should().Be(ambiguous ? submittedId : null);
        if (result.ErrorMessage is not null)
        {
            result.ErrorMessage.Should().NotContain("fixture-key");
            result.ErrorMessage.Should().NotContain("fixture-user");
            result.ErrorMessage.Should().NotContain(Recipient);
            result.ErrorMessage.Should().NotContain("private body");
        }
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_GeneratesDistinctReferences()
    {
        using var firstHandler = new MockHttpMessageHandler();
        using var secondHandler = new MockHttpMessageHandler();
        foreach (var handler in new[] { firstHandler, secondHandler })
            handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json",
                """{"status":"ACCEPTD","message":"Message Accepted For Processing"}""");

        var first = await CreateProvider(firstHandler).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });
        var second = await CreateProvider(secondHandler).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });
        first.ProviderMessageId.Should().NotBeNull();
        second.ProviderMessageId.Should().NotBe(first.ProviderMessageId);
    }

    [Fact]
    public void UseWigalFrog_RegistersNamedProvider()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
            {
                o.DefaultProvider = "wigal";
                o.Providers.Add("wigal", new SmsProviderOptions { Type = SmsProviderType.WigalFrog });
            })
            .UseWigalFrog("wigal", o =>
            {
                o.ApiKey = "fixture-key";
                o.Username = "fixture-user";
                o.SenderId = "MyApp";
            });

        using var provider = services.BuildServiceProvider();
        var adapter = provider.GetServices<ISmsProvider>().Should().ContainSingle().Which;
        adapter.Name.Should().Be("wigal");
        adapter.Type.Should().Be(SmsProviderType.WigalFrog);
    }

    [Theory]
    [InlineData(null, "user", "sender")]
    [InlineData("key", null, "sender")]
    [InlineData("key", "user", null)]
    [InlineData("key\r\n", "user", "sender")]
    public void UseWigalFrog_RejectsInvalidConfiguration(string? key, string? user, string? sender)
    {
        var services = new ServiceCollection();
        var builder = services.AddSmsBridge(o => o.DefaultProvider = "wigal");
        var act = () => builder.UseWigalFrog("wigal", o =>
        {
            o.ApiKey = key;
            o.Username = user;
            o.SenderId = sender;
        });
        act.Should().Throw<SmsBridgeException>();
    }

    private static WigalFrogSmsProvider CreateProvider(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.WigalFrog").Returns(_ => handler.ToHttpClient());
        return new WigalFrogSmsProvider("wigal",
            new WigalFrogOptions { ApiKey = "fixture-key", Username = "fixture-user", SenderId = "MyApp" }, factory);
    }
}
