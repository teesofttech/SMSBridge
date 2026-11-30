using System.Net;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.KudiSms;

namespace SmsBridge.ProviderTests;

public sealed class KudiSmsProviderTests
{
    private const string SendUrl = "https://my.kudisms.net/api/corporate";
    private const string Recipient = "+2348012345678";
    private const string Message = "Hello & welcome + café";

    [Theory]
    [InlineData(null, "SmsBridge")]
    [InlineData("Override", "Override")]
    public async Task SendAsync_PostsTheCorporateMultipartForm(string? from, string expectedSender)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .WithHeaders("Accept", "application/json")
            .Respond(async request =>
            {
                request.RequestUri!.Query.Should().BeEmpty();
                request.Headers.Authorization.Should().BeNull();
                request.Content!.Headers.ContentType!.MediaType.Should().Be("multipart/form-data");
                var form = (MultipartFormDataContent)request.Content;
                var fields = new Dictionary<string, string>();
                foreach (var part in form)
                    fields.Add(part.Headers.ContentDisposition!.Name!.Trim('"'), await part.ReadAsStringAsync());

                fields.Should().BeEquivalentTo(new Dictionary<string, string>
                {
                    ["token"] = "test-key",
                    ["senderID"] = expectedSender,
                    ["recipients"] = "2348012345678",
                    ["message"] = Message
                });
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"status":"success","error_code":"000","data":"2348012345678|sms-123"}""")
                };
            });

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, From = from, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("sms-123");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_RejectsMultipleRecipientsBeforeMakingARequest()
    {
        using var handler = new MockHttpMessageHandler();
        var result = await BuildProvider(handler).SendAsync(
            new SmsMessage { To = "+2348012345678,2348098765432", Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("invalid_recipient");
        handler.GetMatchCount(handler.Fallback).Should().Be(0);
    }

    private static KudiSmsSmsProvider BuildProvider(MockHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(HttpClientNames.KudiSms).Returns(handler.ToHttpClient());
        return new KudiSmsSmsProvider("kudisms",
            new KudiSmsOptions { ApiKey = "test-key", From = "SmsBridge" }, factory);
    }
}
