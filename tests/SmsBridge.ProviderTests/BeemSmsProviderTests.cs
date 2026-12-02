using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;
using SmsBridge.Providers.Beem;

namespace SmsBridge.ProviderTests;

public sealed class BeemSmsProviderTests
{
    private const string SendUrl = "https://apisms.beem.africa/v1/send";
    private const string MessageBody = "Hello & goodbye";
    private const string Recipient = "+255700000001";

    [Theory]
    [InlineData(null, "MyApp")]
    [InlineData("Override", "Override")]
    public async Task SendAsync_UsesBasicAuthenticationAndOneInternationalRecipient(string? from, string expectedSender)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(async request =>
        {
            request.RequestUri!.Query.Should().BeEmpty();
            request.Headers.Authorization!.Scheme.Should().Be("Basic");
            var credentials = Encoding.UTF8.GetString(Convert.FromBase64String(request.Headers.Authorization.Parameter!));
            credentials.Should().Be("api-key:secret:key");
            request.Headers.Accept.ToString().Should().Be("application/json");
            request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
            var payload = JsonNode.Parse(await request.Content.ReadAsStringAsync());
            JsonNode.DeepEquals(payload, JsonNode.Parse($$"""
                {"source_addr":"{{expectedSender}}","message":"Hello & goodbye","encoding":0,
                 "recipients":[{"recipient_id":1,"dest_addr":"255700000001"}]}
                """)).Should().BeTrue();

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"successful":true,"code":100,"request_id":67,"valid":1,"invalid":0,"duplicates":0}
                    """)
            };
        });

        var result = await CreateProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody, From = from });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("67");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(200, """{"successful":true,"code":100,"request_id":"txn-123","valid":1,"invalid":0,"duplicates":0,"opted_out":0,"total_validated":1}""",
        true, "txn-123", null, false, false)]
    [InlineData(200, """{"successful":true,"code":100,"request_id":"txn-123","valid":1,"total_validated":0}""",
        false, null, null, false, true)]
    [InlineData(200, """{"successful":true,"code":100,"request_id":"txn-123","valid":1,"total_validated":2}""",
        false, null, null, false, true)]
    [InlineData(200, """{"successful":true,"code":100,"request_id":"txn-123","valid":1,"total_validated":"1"}""",
        false, null, null, false, true)]
    [InlineData(200, """{"successful":true,"code":100,"request_id":"txn-123","valid":0,"invalid":1,"duplicates":0}""",
        false, null, "invalid_recipient", false, false)]
    [InlineData(200, """{"successful":false,"code":100,"valid":0,"invalid":0,"opted_out":1}""",
        false, null, "recipient_opted_out", false, false)]
    [InlineData(200, """{"successful":false,"valid":0,"duplicates":1}""",
        false, null, "duplicate_recipient", false, true)]
    [InlineData(200, """{"successful":true,"code":100,"request_id":"txn-123","valid":1,"invalid":1}""",
        false, null, null, false, true)]
    [InlineData(200, """{"successful":true,"code":100,"request_id":"txn-123"}""",
        false, null, null, false, true)]
    [InlineData(200, """{"successful":true,"code":100,"valid":1}""",
        false, null, null, false, true)]
    [InlineData(200, """{"successful":true,"code":100,"request_id":"txn-123","valid":1,"invalid":"bogus"}""",
        false, null, null, false, true)]
    [InlineData(200, """{"successful":false,"code":103,"message":"Sensitive description"}""",
        false, null, "103", true, true)]
    [InlineData(400, """{"code":111,"message":"Sensitive description"}""",
        false, null, "111", false, false)]
    [InlineData(401, """{"code":120,"message":"Sensitive description"}""",
        false, null, "120", false, false)]
    [InlineData(429, "{}", false, null, "429", true, false)]
    [InlineData(503, """{"code":111,"message":"Sensitive description"}""",
        false, null, "503", true, true)]
    [InlineData(200, "<html>Unexpected response</html>", false, null, null, false, true)]
    public async Task SendAsync_MapsSubmissionAndUncertainty(int httpStatus, string json, bool successful,
        string? messageId, string? errorCode, bool transient, bool mayHaveBeenAccepted)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond((HttpStatusCode)httpStatus, "application/json", json);

        var result = await CreateProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = MessageBody });

        result.Success.Should().Be(successful);
        result.ProviderMessageId.Should().Be(messageId);
        result.ErrorCode.Should().Be(errorCode);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(mayHaveBeenAccepted);
        result.ErrorMessage?.Should().NotContain("Sensitive description");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public void UseBeem_RegistersTheNamedProvider()
    {
        var services = new ServiceCollection();
        services.AddSmsBridge(options =>
            {
                options.DefaultProvider = "beem";
                options.Providers.Add("beem", new SmsProviderOptions { Type = SmsProviderType.Beem });
            })
            .UseBeem("beem", options =>
            {
                options.ApiKey = "key";
                options.SecretKey = "secret";
                options.SenderId = "MyApp";
            });
        using var provider = services.BuildServiceProvider();

        var adapter = provider.GetServices<ISmsProvider>().Should().ContainSingle().Which;
        adapter.Name.Should().Be("beem");
        adapter.Type.Should().Be(SmsProviderType.Beem);
    }

    private static BeemSmsProvider CreateProvider(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient("SmsBridge.Beem").Returns(handler.ToHttpClient());
        return new BeemSmsProvider("beem",
            new BeemOptions { ApiKey = "api-key", SecretKey = "secret:key", SenderId = "MyApp" }, factory);
    }
}
