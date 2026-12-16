using System.Text.Json;
using SmsBridge.Abstractions;
using SmsBridge.Providers.SmsLive247;

namespace SmsBridge.ProviderTests;

public sealed class SmsLive247ResponseMapperTests
{
    // SmsMessageResponse schema from POST /api/v5/sms, checked 16 December 2026 (no example is published).
    internal const string Sent = """
        {"batchID":1234567,"messageID":"a3f1c2d4-5e6f-4a7b-8c9d-0e1f2a3b4c5d","senderID":"MyBrand",
         "messageText":"Hello","phoneNumber":"2348012345678","dateSubmitted":"2026-12-16T09:00:00Z",
         "creditsCharged":1.0,"reports":null}
        """;

    [Fact]
    public void DocumentedResponse_IsAcceptedWithMessageId()
    {
        var result = Map(Sent, 200);
        result.Success.Should().BeTrue();
        result.Provider.Should().Be("live");
        result.ProviderMessageId.Should().Be("a3f1c2d4-5e6f-4a7b-8c9d-0e1f2a3b4c5d");
        result.Status.Should().Be(SmsDeliveryStatus.Accepted);
    }

    // The introduction describes responses as carrying their result in a "data" key.
    [Fact]
    public void DataWrappedResponse_IsAccepted()
    {
        var result = Map("""{"data":{"batchID":1,"messageID":"msg-1"}}""", 200);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("msg-1");
    }

    // No example is published, so a numeric messageID is read as its digits.
    [Fact]
    public void NumericMessageId_IsAccepted()
    {
        var result = Map("""{"batchID":1,"messageID":9007199254740993}""", 200);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("9007199254740993");
    }

    [Theory]
    [InlineData(401, """{"code":401,"message":"private","errors":[]}""")]
    [InlineData(400, """{"code":400,"message":"private","errors":[{"field":"phoneNumber","message":"private"}]}""")]
    [InlineData(403, "")]
    [InlineData(404, "not json")]
    public void ClientErrors_ArePermanent(int status, string body)
    {
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(status.ToString());
        result.ErrorMessage.Should().NotContain("private");
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    // The documented error envelope { code, message, errors } is a refusal even on a 2xx.
    [Fact]
    public void SuccessStatusWithErrorEnvelope_IsPermanentWithCode()
    {
        var result = Map("""{"code":400,"message":"private","errors":[]}""", 200);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("400");
        result.ErrorMessage.Should().NotContain("private");
        result.MayHaveBeenAccepted.Should().BeFalse();
    }

    [Theory]
    [InlineData(408)] [InlineData(429)] [InlineData(500)] [InlineData(503)]
    public void ServerErrors_AreTransientAndUncertain(int status)
    {
        var result = Map("""{"code":500,"message":"private"}""", status);
        result.ErrorCode.Should().Be(status.ToString());
        result.IsTransientFailure.Should().BeTrue();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    [Theory]
    [InlineData(200, """{"batchID":1}""", null)]
    [InlineData(200, """{"messageID":"bad id!"}""", null)]
    [InlineData(200, "not json", null)]
    [InlineData(302, "", "302")]
    public void UnconfirmedOrRedirected_IsUncertainAndNotTransient(int status, string body, string? code)
    {
        var result = Map(body, status);
        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be(code);
        result.IsTransientFailure.Should().BeFalse();
        result.MayHaveBeenAccepted.Should().BeTrue();
    }

    private static SmsSendResult Map(string body, int status)
    {
        JsonElement root = default;
        try { root = JsonDocument.Parse(body).RootElement; } catch (JsonException) { }
        return SmsLive247SmsResponseMapper.Map("live", root, status);
    }
}
