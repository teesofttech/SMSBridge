using System.Net;
using System.Text.Json;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.Voicebip;

namespace SmsBridge.ProviderTests;

public sealed class VoicebipProviderTests
{
    private const string SendUrl = "https://api.voicebip.com/v1/messages";
    private const string AgentId = "agt_example";
    private const string SandboxSender = "+2348000001000";
    private const string SandboxRecipient = "+2348000002000";

    [Theory]
    [InlineData("pk_test_example", SandboxSender, null, SandboxRecipient, SandboxSender, true)]
    [InlineData("pk_live_example", "+2348031000001", "+2348031000002", "+2348061234567", "+2348031000002", false)]
    public async Task SendAsync_UsesTheSameEndpointForSandboxAndProductionKeys(
        string apiKey, string defaultSender, string? overrideSender, string recipient, string expectedSender, bool sandbox)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .WithHeaders("Authorization", $"Bearer {apiKey}")
            .WithHeaders("Accept", "application/json")
            .With(request => request.Content?.Headers.ContentType?.MediaType == "application/json")
            .Respond(async request =>
            {
                using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
                var payload = json.RootElement;
                payload.EnumerateObject().Select(property => property.Name).Should()
                    .BeEquivalentTo(new[] { "agent_id", "channel", "from_number", "to_number", "body" });
                payload.GetProperty("agent_id").GetString().Should().Be(AgentId);
                payload.GetProperty("channel").GetString().Should().Be("sms");
                payload.GetProperty("from_number").GetString().Should().Be(expectedSender);
                payload.GetProperty("to_number").GetString().Should().Be(recipient);
                payload.GetProperty("body").GetString().Should().Be("Hello & welcome");

                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent(sandbox
                        ? """{"message_id":"msg-example","status":"queued","is_sandbox":true}"""
                        : """{"message_id":"msg-example","status":"queued"}""")
                };
            });

        var result = await BuildProvider(handler, apiKey, defaultSender).SendAsync(
            new SmsMessage { To = recipient, From = overrideSender, Body = "Hello & welcome" });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Queued);
        result.ProviderMessageId.Should().Be("msg-example");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_OptOutIsPermanentAndDoesNotExposeProviderMessage()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.UnprocessableEntity, "application/json",
            """{"error_code":"OPT_OUT_ENFORCED","message":"Recipient +2348000002000 opted out."}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = SandboxRecipient, Body = "Hello" });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("OPT_OUT_ENFORCED");
        result.ErrorMessage.Should().NotContain(SandboxRecipient);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
        handler.VerifyNoOutstandingExpectation();
    }

    private static VoicebipSmsProvider BuildProvider(MockHttpMessageHandler handler,
        string apiKey = "pk_test_example", string from = SandboxSender)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(HttpClientNames.Voicebip).Returns(handler.ToHttpClient());
        var options = new VoicebipOptions { ApiKey = apiKey, AgentId = AgentId, From = from };
        return new VoicebipSmsProvider("voicebip", options, factory);
    }
}
