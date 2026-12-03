using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Options;
using SmsBridge.Providers.BulkSms;

namespace SmsBridge.ProviderTests;

public sealed class BulkSmsProviderTests
{
    private const string Endpoint = "https://api.bulksms.com/v1/messages?auto-unicode=true";
    private const string Accepted = """[{"id":"message-123","to":"+447700900000","status":{"type":"ACCEPTED"}}]""";

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("MyApp", null, "MyApp")]
    [InlineData("MyApp", "Override", "Override")]
    [InlineData("MyApp", " ", "MyApp")]
    public async Task SendAsync_UsesOfficialJsonContract(string? configured, string? from, string? expected)
    {
        using var http = new MockHttpMessageHandler();
        http.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            request.Headers.Authorization!.Scheme.Should().Be("Basic");
            Encoding.UTF8.GetString(Convert.FromBase64String(request.Headers.Authorization.Parameter!)).Should().Be("fixture-id:fixture:secret");
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            var payload = JsonNode.Parse(await request.Content.ReadAsStringAsync())!.AsObject();
            payload["to"]!.GetValue<string>().Should().Be("+447700900000");
            payload["body"]!.GetValue<string>().Should().Be("Hello & goodbye 🌍");
            payload.Count.Should().Be(expected is null ? 2 : 3);
            if (expected is not null) payload["from"]!.GetValue<string>().Should().Be(expected);
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent(Accepted) };
        });
        var result = await Create(http, configured).SendAsync(new SmsMessage { To = "+447700900000", Body = "Hello & goodbye 🌍", From = from });
        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("message-123");
        http.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(201, "[]", false, true)]
    [InlineData(201, "{}", false, true)]
    [InlineData(201, "null", false, true)]
    [InlineData(201, "<html>bad</html>", false, true)]
    [InlineData(201, """[{"id":"m","to":"+447700900000","status":{"type":"FAILED"}}]""", false, true)]
    [InlineData(201, """[{"id":"m","to":"+447700900001","status":{"type":"ACCEPTED"}}]""", false, true)]
    [InlineData(201, """[{"id":123,"to":"+447700900000","status":{"type":"ACCEPTED"}}]""", false, true)]
    [InlineData(201, """[{"id":"","to":"+447700900000","status":{"type":"ACCEPTED"}}]""", false, true)]
    [InlineData(201, """[{"id":"m","to":"+447700900000","status":{"type":"SCHEDULED"}}]""", false, true)]
    [InlineData(200, Accepted, false, true)]
    [InlineData(400, """{"detail":"fixture-id fixture:secret +447700900000 private body"}""", false, false)]
    [InlineData(401, "{}", false, false)]
    [InlineData(403, "{}", false, false)]
    [InlineData(408, "{}", true, true)]
    [InlineData(429, "{}", true, true)]
    [InlineData(429, "invalid", true, true)]
    [InlineData(503, "{}", true, true)]
    public async Task SendAsync_RejectsOrPreservesAmbiguity(int status, string response, bool transient, bool ambiguous)
    {
        using var http = new MockHttpMessageHandler();
        http.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, "application/json", response);
        var result = await Create(http).SendAsync(new SmsMessage { To = "+447700900000", Body = "private body" });
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.IsTransientFailure.Should().Be(transient);
        result.ErrorMessage.Should().NotContain("fixture-id");
        result.ErrorMessage.Should().NotContain("fixture:secret");
        result.ErrorMessage.Should().NotContain("+447700900000");
        result.ErrorMessage.Should().NotContain("private body");
        http.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("447700900000")]
    [InlineData("+0")]
    [InlineData("+447700900000,+447700900001")]
    public async Task SendAsync_RejectsInvalidRecipientWithoutHttp(string recipient)
    {
        using var http = new MockHttpMessageHandler();
        var result = await Create(http).SendAsync(new SmsMessage { To = recipient, Body = "test" });
        result.ErrorCode.Should().Be("invalid_recipient");
        http.GetMatchCount(http.Fallback).Should().Be(0);
    }

    private static BulkSmsSmsProvider Create(MockHttpMessageHandler handler, string? from = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.BulkSms").Returns(handler.ToHttpClient());
        return new BulkSmsSmsProvider("bulksms", new BulkSmsOptions { TokenId = "fixture-id", TokenSecret = "fixture:secret", From = from }, factory);
    }
}
