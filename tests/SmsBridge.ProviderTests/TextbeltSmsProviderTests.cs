using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.Textbelt;

namespace SmsBridge.ProviderTests;

public sealed class TextbeltSmsProviderTests
{
    private const string SendUrl = "https://textbelt.com/text";
    private const string Recipient = "+447700900001";
    private const string MessageBody = "MyApp: Hello & goodbye 🌍";

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("MyApp", null, "MyApp")]
    [InlineData("MyApp", "Override", "Override")]
    [InlineData("MyApp", " ", "MyApp")]
    public async Task SendAsync_PostsDocumentedJsonFields(string? sender, string? from, string? expectedSender)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(async request =>
        {
            request.RequestUri!.Query.Should().BeEmpty();
            request.Headers.Accept.ToString().Should().Be("application/json");
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            var payload = JsonNode.Parse(await request.Content.ReadAsStringAsync());
            var expected = new JsonObject
            {
                ["phone"] = Recipient,
                ["message"] = MessageBody,
                ["key"] = "fixture_test"
            };
            if (expectedSender is not null)
                expected["sender"] = expectedSender;
            JsonNode.DeepEquals(payload, expected).Should().BeTrue();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"success":true,"quotaRemaining":40,"textId":12345}""")
            };
        });

        var result = await CreateProvider(handler, sender).SendAsync(new SmsMessage
        {
            To = Recipient, Body = MessageBody, From = from
        });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("12345");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, """{"success":true,"quotaRemaining":40,"textId":12345}""", true, "12345", null, false, false)]
    [InlineData(200, """{"success":true,"textId":900719925474099312345}""", true, "900719925474099312345", null, false, false)]
    [InlineData(200, """{"success":true,"textId":"12345"}""", true, "12345", null, false, false)]
    [InlineData(200, """{"success":false,"quotaRemaining":0,"error":"Out of quota"}""", false, null, "out_of_quota", false, false)]
    [InlineData(200, """{"success":false,"error":"Incomplete request"}""", false, null, "incomplete_request", false, false)]
    [InlineData(200, """{"success":false,"error":"private fixture_test +447700900001 MyApp: Hello"}""", false, null, "provider_rejected", false, false)]
    [InlineData(400, """{"success":false,"error":"Incomplete request"}""", false, null, "incomplete_request", false, false)]
    [InlineData(200, """{"success":true}""", false, null, null, false, true)]
    [InlineData(200, """{"success":true,"textId":""}""", false, null, null, false, true)]
    [InlineData(200, """{"success":true,"textId":123,"error":"contradiction"}""", false, null, null, false, true)]
    [InlineData(200, """{"success":false,"textId":123,"error":"Out of quota"}""", false, null, null, false, true)]
    [InlineData(200, """{"success":"true","textId":123}""", false, null, null, false, true)]
    [InlineData(200, """{"success":false}""", false, null, null, false, true)]
    [InlineData(200, "<html>unexpected</html>", false, null, null, false, true)]
    [InlineData(401, "{}", false, null, "401", false, false)]
    [InlineData(429, "{}", false, null, "429", true, false)]
    [InlineData(408, "{}", false, null, "408", true, true)]
    [InlineData(503, """{"success":false,"error":"Out of quota"}""", false, null, "503", true, true)]
    public async Task SendAsync_MapsDocumentedAndDefensiveResponses(int httpStatus, string json, bool success,
        string? messageId, string? errorCode, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond((HttpStatusCode)httpStatus, "application/json", json);

        var result = await CreateProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Success.Should().Be(success);
        result.ProviderMessageId.Should().Be(messageId);
        result.ErrorCode.Should().Be(errorCode);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        if (result.ErrorMessage is not null)
        {
            result.ErrorMessage.Should().NotContain("fixture_test");
            result.ErrorMessage.Should().NotContain(Recipient);
            result.ErrorMessage.Should().NotContain("MyApp: Hello");
        }
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public void UseTextbelt_RegistersNamedProviderWithOptionalSender()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
            {
                o.DefaultProvider = "textbelt";
                o.Providers.Add("textbelt", new SmsProviderOptions { Type = SmsProviderType.Textbelt });
            })
            .UseTextbelt("textbelt", o => o.ApiKey = "fixture");
        using var provider = services.BuildServiceProvider();
        var adapter = provider.GetServices<ISmsProvider>().Should().ContainSingle().Which;
        adapter.Name.Should().Be("textbelt");
        adapter.Type.Should().Be(SmsProviderType.Textbelt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void UseTextbelt_RejectsMissingApiKey(string? apiKey)
    {
        var services = new ServiceCollection();
        var builder = services.AddSmsBridge(o => o.DefaultProvider = "textbelt");
        var act = () => builder.UseTextbelt("textbelt", o => o.ApiKey = apiKey);
        act.Should().Throw<SmsBridgeException>().WithMessage("*API key*");
    }

    private static TextbeltSmsProvider CreateProvider(MockHttpMessageHandler handler, string? sender = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Textbelt").Returns(handler.ToHttpClient());
        return new TextbeltSmsProvider("textbelt",
            new TextbeltOptions { ApiKey = "fixture_test", Sender = sender }, factory);
    }
}
