using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.MNotify;

namespace SmsBridge.ProviderTests;

public sealed class MNotifyProviderTests
{
    private const string Endpoint = "https://api.mnotify.com/api/sms/quick";
    private const string Recipient = "+233241234567";
    private const string MessageBody = "Hello & goodbye 🌍";
    private const string Key = "fixture+&= key";
    private const string AcceptedResponse = """
        {"status":"success","code":"2000","message":"messages sent successfully",
         "summary":{"_id":"A59CCB70-662D-45EF-9976-1EFAD249793D","type":"API QUICK SMS",
                    "total_sent":1,"international_dropped":0,"contacts":1,"total_rejected":0,
                    "numbers_sent":["0241234567"],"credit_used":1,"credit_left":1483}}
        """;

    [Theory]
    [InlineData("+233241234567", null, "MyApp", "0241234567")]
    [InlineData("233241234567", "Override", "Override", "0241234567")]
    [InlineData("0241234567", " ", "MyApp", "0241234567")]
    [InlineData("+221771234567", null, "MyApp", "+221771234567")]
    public async Task SendAsync_UsesDocumentedQuickSend(string recipient, string? from,
        string sender, string expectedRecipient)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint + "*").Respond(async request =>
        {
            request.RequestUri!.GetLeftPart(UriPartial.Path).Should().Be(Endpoint);
            request.RequestUri.Query.Should().Be("?key=fixture%2B%26%3D%20key");
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            request.Headers.Accept.ToString().Should().Be("application/json");

            var payload = JsonNode.Parse(await request.Content.ReadAsStringAsync());
            var expected = new JsonObject
            {
                ["recipient"] = new JsonArray(JsonValue.Create(expectedRecipient)),
                ["sender"] = sender,
                ["message"] = MessageBody,
                ["is_schedule"] = false,
                ["schedule_date"] = ""
            };
            JsonNode.DeepEquals(payload, expected).Should().BeTrue();

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(AcceptedResponse.Replace("0241234567", expectedRecipient, StringComparison.Ordinal)) };
        });

        var result = await CreateProvider(handler).SendAsync(new SmsMessage
        {
            To = recipient, Body = MessageBody, From = from
        });
        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("A59CCB70-662D-45EF-9976-1EFAD249793D");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, """{"status":"success","code":"2000","summary":{"_id":"campaign","contacts":1,"total_sent":0,"total_rejected":1,"numbers_sent":[]}}""", "recipient_rejected", false, false)]
    [InlineData(200, """{"status":"success","code":"2000","summary":{"_id":"campaign","contacts":1,"total_sent":0,"total_rejected":0,"international_dropped":1,"numbers_sent":[]}}""", "international_dropped", false, false)]
    [InlineData(200, """{"status":"success","code":"2000","summary":{"_id":"campaign","contacts":1,"total_sent":1,"total_rejected":1}}""", null, false, true)]
    [InlineData(200, """{"status":"success","code":"2000","summary":{"_id":"campaign","contacts":1,"total_sent":1,"total_rejected":0,"international_dropped":1}}""", null, false, true)]
    [InlineData(200, """{"status":"success","code":"2000","summary":{"_id":"campaign","contacts":1,"total_sent":1,"total_rejected":0,"numbers_sent":[]}}""", null, false, true)]
    [InlineData(200, """{"status":"success","code":"2000","summary":{"contacts":1,"total_sent":1,"total_rejected":0}}""", null, false, true)]
    [InlineData(200, """{"status":"success","code":"2000","summary":{"_id":"campaign","contacts":1,"total_sent":1,"total_rejected":0,"numbers_sent":["0200000000"]}}""", null, false, true)]
    [InlineData(200, """{"status":"success","code":"2000","summary":{"_id":"campaign"}}""", null, false, true)]
    [InlineData(200, """{"status":"success","code":"2000","summary":{"_id":"campaign","contacts":1,"total_sent":"1","total_rejected":0}}""", null, false, true)]
    [InlineData(200, """{"status":"error","message":"fixture+&= key +233241234567 private body"}""", null, false, true)]
    [InlineData(200, "<html>unexpected response</html>", null, false, true)]
    [InlineData(401, """{"message":"fixture+&= key"}""", "401", false, false)]
    [InlineData(422, """{"message":"+233241234567 private body"}""", "422", false, false)]
    [InlineData(408, "{}", "408", true, true)]
    [InlineData(429, "{}", "429", true, false)]
    [InlineData(503, """{"status":"success","code":"2000"}""", "503", true, true)]
    public async Task SendAsync_MapsRejectedOrAmbiguousSubmission(int httpStatus, string json,
        string? code, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, Endpoint + "*")
            .Respond((HttpStatusCode)httpStatus, "application/json", json);
        var result = await CreateProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Success.Should().BeFalse();
        result.ProviderMessageId.Should().BeNull();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotBeNull();
        result.ErrorMessage.Should().NotContain(Key);
        result.ErrorMessage.Should().NotContain(Recipient);
        result.ErrorMessage.Should().NotContain("private body");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_RejectsOverlongSenderOverrideWithoutHttp()
    {
        using var handler = new MockHttpMessageHandler();
        var result = await CreateProvider(handler).SendAsync(new SmsMessage
        {
            To = Recipient, Body = MessageBody, From = "TwelveChars!"
        });
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("invalid_sender");
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(null, "MyApp")]
    [InlineData("", "MyApp")]
    [InlineData("key", null)]
    [InlineData("key", " ")]
    [InlineData("key", "TwelveChars!")]
    public void UseMNotify_RejectsMissingOrInvalidConfiguration(string? key, string? sender)
    {
        var services = new ServiceCollection();
        var builder = services.AddSmsBridge(o => o.DefaultProvider = "mnotify");
        var act = () => builder.UseMNotify("mnotify", o =>
        {
            o.ApiKey = key;
            o.Sender = sender;
        });
        act.Should().Throw<SmsBridgeException>();
    }

    [Fact]
    public void UseMNotify_RegistersNamedProvider()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(o =>
            {
                o.DefaultProvider = "mnotify";
                o.Providers.Add("mnotify", new SmsProviderOptions { Type = SmsProviderType.MNotify });
            })
            .UseMNotify("mnotify", o =>
            {
                o.ApiKey = "fixture";
                o.Sender = "MyApp";
            });
        using var provider = services.BuildServiceProvider();
        var adapter = provider.GetServices<ISmsProvider>().Should().ContainSingle().Which;
        adapter.Name.Should().Be("mnotify");
        adapter.Type.Should().Be(SmsProviderType.MNotify);
    }

    private static MNotifySmsProvider CreateProvider(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.MNotify").Returns(handler.ToHttpClient());
        return new MNotifySmsProvider("mnotify", new MNotifyOptions { ApiKey = Key, Sender = "MyApp" }, factory);
    }
}
