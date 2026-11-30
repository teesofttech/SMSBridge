using System.Net;
using System.Text.Json;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Mesaj;

namespace SmsBridge.ProviderTests;

public sealed class MesajProviderTests
{
    private const string SendUrl = "https://api.mesaj.cloud:25274/client/sms/send/bulk";

    [Theory]
    [InlineData(null, MesajMessageType.Transactional, "SmsBridge", "TRANSACTIONAL")]
    [InlineData("Override", MesajMessageType.Promotional, "Override", "PROMOTIONAL")]
    public async Task SendAsync_PostsSwaggerBulkFormatWithOneRecipient(
        string? from, MesajMessageType type, string expectedSender, string expectedType)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .WithHeaders("Authorization", "Bearer test-key")
            .WithHeaders("Accept", "application/json")
            .With(request => request.Content?.Headers.ContentType?.MediaType == "application/json")
            .Respond(async request =>
            {
                using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
                var data = json.RootElement.GetProperty("data").EnumerateArray().Single();
                data.EnumerateObject().Select(property => property.Name).Should()
                    .BeEquivalentTo(new[] { "shortCode", "message", "type", "recipients" });
                data.GetProperty("shortCode").GetString().Should().Be(expectedSender);
                data.GetProperty("message").GetString().Should().Be("Hello & welcome");
                data.GetProperty("type").GetString().Should().Be(expectedType);
                data.GetProperty("recipients").EnumerateArray().Select(value => value.GetString())
                    .Should().Equal("2348012345678");
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent("""[{"status":"PENDING","reference":"sms-123"}]""")
                };
            });

        var result = await BuildProvider(handler, type).SendAsync(
            new SmsMessage { To = "+2348012345678", From = from, Body = "Hello & welcome" });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Queued);
        result.ProviderMessageId.Should().Be("sms-123");
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity, "422", false, false)]
    [InlineData(HttpStatusCode.TooManyRequests, "429", true, false)]
    [InlineData(HttpStatusCode.RequestTimeout, "408", true, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "503", true, true)]
    public async Task SendAsync_MapsHttpFailuresWithoutEchoingProviderPayload(
        HttpStatusCode status, string code, bool transient, bool ambiguous)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .Respond(status, "application/json", """{"message":"Sensitive provider text"}""");

        var result = await BuildProvider(handler, MesajMessageType.Transactional).SendAsync(
            new SmsMessage { To = "+2348012345678", Body = "Hello" });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(ambiguous);
        result.ErrorMessage.Should().NotContain("Sensitive provider text");
        handler.VerifyNoOutstandingExpectation();
    }

    private static MesajSmsProvider BuildProvider(MockHttpMessageHandler handler, MesajMessageType type)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(HttpClientNames.Mesaj).Returns(handler.ToHttpClient());
        return new MesajSmsProvider("mesaj",
            new MesajOptions { ApiKey = "test-key", From = "SmsBridge", MessageType = type }, factory);
    }
}
