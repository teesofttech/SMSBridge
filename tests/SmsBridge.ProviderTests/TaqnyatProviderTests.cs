using System.Net;
using System.Text.Json.Nodes;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Options;
using SmsBridge.Providers.Taqnyat;

namespace SmsBridge.ProviderTests;

public sealed class TaqnyatProviderTests
{
    private const string Endpoint = "https://api.taqnyat.sa/v1/messages";
    private const string Accepted = """{"statusCode":201,"messageId":5452899970,"totalCount":1,"accepted":"[966500000000,]","rejected":"[]"}""";

    [Theory]
    [InlineData("+966500000000", null, "MyApp")]
    [InlineData("966500000000", "Override", "Override")]
    [InlineData("+966500000000", " ", "MyApp")]
    public async Task SendAsync_UsesOfficialBearerJsonContract(string recipient, string? from, string sender)
    {
        using var http = new MockHttpMessageHandler();
        http.Expect(HttpMethod.Post, Endpoint).Respond(async request =>
        {
            request.RequestUri!.Query.Should().BeEmpty();
            request.Headers.Authorization!.Scheme.Should().Be("Bearer");
            request.Headers.Authorization.Parameter.Should().Be("fixture-token");
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            var payload = JsonNode.Parse(await request.Content.ReadAsStringAsync());
            var expected = new JsonObject { ["recipients"] = new JsonArray("966500000000"), ["body"] = "Hello & goodbye 🌍", ["sender"] = sender };
            JsonNode.DeepEquals(payload, expected).Should().BeTrue();
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent(Accepted) };
        });
        var result = await Create(http).SendAsync(new SmsMessage { To = recipient, Body = "Hello & goodbye 🌍", From = from });
        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("5452899970");
        http.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("\"5452899970\"", "[966500000000]")]
    [InlineData("9007199254740993", "[966500000000,]")]
    [InlineData("\"message-id-123\"", "[966500000000,]")]
    [InlineData("\"019cbeaa-45d6-7d12-b728-81d3fbbb2240\"", "[966500000000]")]
    public async Task SendAsync_PreservesUnconstrainedStringAndLargeNumericIdentifiers(string id, string accepted)
    {
        using var http = new MockHttpMessageHandler();
        http.Expect(HttpMethod.Post, Endpoint).Respond(HttpStatusCode.Created, "application/json",
            $$"""{"statusCode":201,"messageId":{{id}},"totalCount":1,"accepted":"{{accepted}}","rejected":"[]"}""");
        var result = await Create(http).SendAsync(new SmsMessage { To = "+966500000000", Body = "test" });
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be(id.Trim('"'));
    }

    [Theory]
    [InlineData("\" \\t \" ")]
    [InlineData("\"token\\nvalue\"")]
    public async Task SendAsync_RejectsBlankOrControlCharacterIdentifier(string id)
    {
        using var http = new MockHttpMessageHandler();
        http.Expect(HttpMethod.Post, Endpoint).Respond(HttpStatusCode.Created, "application/json",
            $$"""{"statusCode":201,"messageId":{{id}},"totalCount":1,"accepted":"[966500000000,]","rejected":"[]"}""");
        var result = await Create(http).SendAsync(new SmsMessage { To = "+966500000000", Body = "test" });
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(201, "{}", false, true)]
    [InlineData(201, "null", false, true)]
    [InlineData(201, "invalid", false, true)]
    [InlineData(201, """{"statusCode":201,"messageId":1,"totalCount":0,"accepted":"[]","rejected":"[966500000000,]"}""", false, true)]
    [InlineData(201, """{"statusCode":201,"messageId":1,"totalCount":1,"accepted":"[966500000001,]","rejected":"[]"}""", false, true)]
    [InlineData(201, """{"statusCode":201,"messageId":1,"totalCount":1,"accepted":"[966500000000,]","rejected":"[966500000000,]"}""", false, true)]
    [InlineData(201, """{"statusCode":201,"messageId":1,"totalCount":1,"accepted":"[966500000000,,]","rejected":"[]"}""", false, true)]
    [InlineData(201, """{"statusCode":"201","messageId":1,"totalCount":1,"accepted":"[966500000000,]","rejected":"[]"}""", false, true)]
    [InlineData(201, """{"statusCode":201,"msgId":1,"totalCount":1,"accepted":"[966500000000,]","rejected":"[]"}""", false, true)]
    [InlineData(201, """{"statusCode":400,"message":"fixture-token private body"}""", false, true)]
    [InlineData(200, Accepted, false, true)]
    [InlineData(400, """{"statusCode":400,"message":"fixture-token +966500000000 private body"}""", false, false)]
    [InlineData(401, "{}", false, false)]
    [InlineData(403, "{}", false, false)]
    [InlineData(405, "{}", false, false)]
    [InlineData(408, "{}", true, true)]
    [InlineData(429, "{}", true, true)]
    [InlineData(429, "invalid", true, true)]
    [InlineData(503, "{}", true, true)]
    public async Task SendAsync_RejectsOrPreservesAmbiguity(int status, string response, bool transient, bool ambiguous)
    {
        using var http = new MockHttpMessageHandler();
        http.Expect(HttpMethod.Post, Endpoint).Respond((HttpStatusCode)status, "application/json", response);
        var result = await Create(http).SendAsync(new SmsMessage { To = "+966500000000", Body = "private body" });
        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.IsTransientFailure.Should().Be(transient);
        result.ErrorMessage.Should().NotContain("fixture-token");
        result.ErrorMessage.Should().NotContain("+966500000000");
        result.ErrorMessage.Should().NotContain("private body");
        http.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("00966500000000")]
    [InlineData("+0")]
    [InlineData("+966500000000,+966500000001")]
    [InlineData("966 500000000")]
    public async Task SendAsync_RejectsInvalidRecipientWithoutHttp(string recipient)
    {
        using var http = new MockHttpMessageHandler();
        var result = await Create(http).SendAsync(new SmsMessage { To = recipient, Body = "test" });
        result.ErrorCode.Should().Be("invalid_recipient");
        http.GetMatchCount(http.Fallback).Should().Be(0);
    }

    private static TaqnyatSmsProvider Create(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Taqnyat").Returns(handler.ToHttpClient());
        return new TaqnyatSmsProvider("taqnyat", new TaqnyatOptions { BearerToken = "fixture-token", From = "MyApp" }, factory);
    }
}
