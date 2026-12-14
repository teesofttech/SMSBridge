using System.Net;
using System.Text;
using System.Text.Json;
using NSubstitute;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Providers.SmsBoosting;

namespace SmsBridge.ProviderTests;

public sealed class SmsBoostingProviderTests
{
    private const string SendUrl = "https://login.smsboosting.com/sms-boot/sms/boosting/v1/messages/simple";
    private const string ApiKey = "fixture-interface-key";
    private const string Recipient = "+12025550123";
    private const string Message = "Your OTP is 123456";
    private const string Accepted = """{"success":true,"code":200,"message":"","result":{"id":"q-42"}}""";

    [Theory]
    [InlineData(null, "MyApp")]
    [InlineData(" ", "MyApp")]
    [InlineData("CustomApp", "CustomApp")]
    public async Task SendAsync_PostsJsonWithBearerKeyAndE164DigitsWithoutPlus(string? from, string expectedSender)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .WithHeaders("Authorization", $"Bearer {ApiKey}")
            .Respond(async request =>
            {
                request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
                using var json = JsonDocument.Parse(await request.Content.ReadAsStringAsync());
                var root = json.RootElement;
                root.GetProperty("numbers").GetString().Should().Be("12025550123");
                root.GetProperty("content").GetString().Should().Be(Message);
                root.GetProperty("from").GetString().Should().Be(expectedSender);
                root.TryGetProperty("smstype", out _).Should().BeFalse();
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(Accepted, Encoding.UTF8, "application/json")
                };
            });

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, From = from, Body = Message });

        result.Success.Should().BeTrue();
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
        result.ProviderMessageId.Should().Be("q-42");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_ForwardsSmsTypeAndCustomBaseUrl()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, "https://proxy.example.com/v1/messages/simple").Respond(async request =>
        {
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            json.RootElement.GetProperty("smstype").GetString().Should().Be("otp");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Accepted) };
        });

        var result = await BuildProvider(handler, smsType: "otp", baseUrl: "https://proxy.example.com/v1/")
            .SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData("1202555")]
    [InlineData("+0123456789")]
    [InlineData("+1202555012a")]
    [InlineData("+12025550123456789")]
    public async Task SendAsync_RejectsInvalidRecipientWithoutSending(string to)
    {
        using var handler = new MockHttpMessageHandler();
        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = to, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("invalid_recipient");
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_EnvelopeRejectionIsPermanent()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl)
            .Respond(HttpStatusCode.OK, "application/json",
                """{"success":false,"code":5001,"message":"rejected","result":null}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("5001");
        result.IsTransientFailure.Should().BeFalse();
        handler.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task SendAsync_MalformedSuccessResponseIsPossiblyAccepted()
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond(HttpStatusCode.OK, "application/json",
            """{"success":true,"code":200,"result":{}}""");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
        handler.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(408, true)]
    [InlineData(429, true)]
    [InlineData(500, true)]
    [InlineData(401, false)]
    public async Task SendAsync_HttpErrorsAreClassified(int status, bool transient)
    {
        using var handler = new MockHttpMessageHandler();
        handler.Expect(HttpMethod.Post, SendUrl).Respond((HttpStatusCode)status, "application/json", "{}");

        var result = await BuildProvider(handler).SendAsync(new SmsMessage { To = Recipient, Body = Message });

        result.Success.Should().BeFalse();
        result.IsTransientFailure.Should().Be(transient);
        result.MayHaveBeenAccepted.Should().Be(status is 408 or >= 500);
        handler.VerifyNoOutstandingExpectation();
    }

    private static ISmsProvider BuildProvider(MockHttpMessageHandler handler,
        string? smsType = null, string? baseUrl = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(HttpClientNames.SmsBoosting).Returns(new HttpClient(handler));
        var options = new SmsBoostingOptions
        {
            ApiKey = ApiKey,
            From = "MyApp",
            SmsType = smsType,
            BaseUrl = baseUrl ?? SmsBoostingSmsRequestMapper.DefaultBaseUrl
        };
        return new SmsBoostingSmsProvider("smsboosting", options, factory);
    }
}
