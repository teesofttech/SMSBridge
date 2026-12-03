using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Options;
using SmsBridge.Providers.RouteMobile;

namespace SmsBridge.ProviderTests;

public sealed class RouteMobileProviderTests
{
    private const string Endpoint = "https://api.rmlconnect.net/bulksms/jsonbulksms";
    private const string Accepted = """{"response":[{"messageid":"MID123","mobileno":"919999999999","status":"1701"}]}""";

    [Theory]
    [InlineData("+919999999999", null, "MyApp", "Plain text", "0")]
    [InlineData("919999999999", "Override", "Override", "Hello 🌍", "2")]
    [InlineData("+919999999999", " ", "MyApp", "back`tick", "2")]
    public async Task SendAsync_UsesOfficialSgnJsonContract(string recipient, string? from, string sender, string body, string type)
    {
        using var http = new MockHttpMessageHandler();
        http.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            request.RequestUri!.Query.Should().BeEmpty();
            request.Headers.Authorization.Should().BeNull();
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            var payload = JsonNode.Parse(await request.Content.ReadAsStringAsync());
            var expected = new JsonObject { ["request"] = new JsonArray(new JsonObject
            {
                ["username"] = "fixture-user", ["password"] = "fixture-password", ["source"] = sender,
                ["destination"] = "919999999999", ["type"] = type, ["dlr"] = "0",
                ["message"] = type == "0" ? body : Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(body))
            }) };
            JsonNode.DeepEquals(payload, expected).Should().BeTrue();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Accepted) };
        });
        var result = await Create(http).SendAsync(new SmsMessage { To = recipient, Body = body, From = from });
        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("MID123");
        http.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("1702", false, false)]
    [InlineData("1703", false, false)]
    [InlineData("1704", false, false)]
    [InlineData("1705", false, false)]
    [InlineData("1706", false, false)]
    [InlineData("1707", false, false)]
    [InlineData("1708", false, false)]
    [InlineData("1025", false, false)]
    [InlineData("1709", true, false)]
    [InlineData("1710", true, true)]
    [InlineData("1715", true, true)]
    [InlineData("9999", false, true)]
    public async Task SendAsync_MapsDocumentedPlatformErrors(string code, bool transient, bool ambiguous)
    {
        using var http = new MockHttpMessageHandler();
        http.Expect(HttpMethod.Post, Endpoint).Respond("application/json",
            $$"""{"response":[{"messageid":"","mobileno":"919999999999","status":"{{code}}"}]}""");
        var result = await Create(http).SendAsync(new SmsMessage { To = "+919999999999", Body = "test" });
        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        if (code != "9999") result.ErrorCode.Should().Be(code);
    }

    [Theory]
    [InlineData(200, "{}", false, true)]
    [InlineData(200, "null", false, true)]
    [InlineData(200, "invalid", false, true)]
    [InlineData(200, """{"response":[]}""", false, true)]
    [InlineData(200, """{"response":[{"messageid":"MID123","mobileno":"919999999998","status":"1701"}]}""", false, true)]
    [InlineData(200, """{"response":[{"messageid":"","mobileno":"919999999999","status":"1701"}]}""", false, true)]
    [InlineData(200, """{"response":[{"messageid":"MID123","mobileno":"919999999999","status":"1703"}]}""", false, true)]
    [InlineData(200, """{"response":[{"messageid":123,"mobileno":"919999999999","status":"1701"}]}""", false, true)]
    [InlineData(200, """{"response":[{"messageid":"MID123","mobileno":"919999999999","status":1701}]}""", false, true)]
    [InlineData(201, Accepted, false, true)]
    [InlineData(400, """{"description":"fixture-user fixture-password +919999999999 private body"}""", false, false)]
    [InlineData(401, "{}", false, false)]
    [InlineData(408, "{}", true, true)]
    [InlineData(429, "{}", true, true)]
    [InlineData(429, "invalid", true, true)]
    [InlineData(503, "{}", true, true)]
    public async Task SendAsync_RejectsOrPreservesAmbiguity(int status, string response, bool transient, bool ambiguous)
    {
        using var http = new MockHttpMessageHandler();
        http.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, "application/json", response);
        var result = await Create(http).SendAsync(new SmsMessage { To = "+919999999999", Body = "private body" });
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.IsTransientFailure.Should().Be(transient);
        result.ErrorMessage.Should().NotContain("fixture-user");
        result.ErrorMessage.Should().NotContain("fixture-password");
        result.ErrorMessage.Should().NotContain("+919999999999");
        result.ErrorMessage.Should().NotContain("private body");
        http.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("00919999999999", null, "invalid_recipient")]
    [InlineData("+0", null, "invalid_recipient")]
    [InlineData("+919999999999,+919999999998", null, "invalid_recipient")]
    [InlineData("+919999999999", "TwelveChars!", "invalid_sender")]
    public async Task SendAsync_RejectsInvalidInputWithoutHttp(string recipient, string? from, string code)
    {
        using var http = new MockHttpMessageHandler();
        var result = await Create(http).SendAsync(new SmsMessage { To = recipient, Body = "test", From = from });
        result.ErrorCode.Should().Be(code);
        http.GetMatchCount(http.Fallback).Should().Be(0);
    }

    private static RouteMobileSmsProvider Create(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.RouteMobile").Returns(handler.ToHttpClient());
        return new RouteMobileSmsProvider("routemobile", new RouteMobileOptions { Username = "fixture-user", Password = "fixture-password", From = "MyApp" }, factory);
    }
}
