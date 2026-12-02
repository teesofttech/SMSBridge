using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmsBridge.Playground;

namespace SmsBridge.IntegrationTests;

public class PlaygroundTests
{
    private const string Recipient = "+447700900001";
    private const string Message = "Playground test";
    private const string VoicebipSender = "+2348000001234";

    [Theory]
    [InlineData("esms-africa", "accepted")]
    [InlineData("esms-africa", "rejected")]
    [InlineData("esms-africa", "ambiguous")]
    [InlineData("voicebip", "accepted")]
    [InlineData("voicebip", "rejected")]
    [InlineData("voicebip", "ambiguous")]
    public async Task SandboxResultMatchesPublicSimulation(string gateway, string scenario)
    {
        using var scenarios = JsonDocument.Parse(await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "PlaygroundScenarios.json")));
        var fixture = scenarios.RootElement.GetProperty(gateway).GetProperty(scenario);
        var handler = new SandboxHttpHandler(gateway, fixture);
        var services = new ServiceCollection().AddLogging();
        var sandbox = SandboxGateways.Register(services, Configuration(new Dictionary<string, string?>
        {
            ["Sandbox:EsmsAfrica:ApiKey"] = "esms_test_example",
            ["Sandbox:Voicebip:ApiKey"] = "pk_test_example",
            ["Sandbox:Voicebip:AgentId"] = "sandbox-agent",
            ["Sandbox:Voicebip:From"] = VoicebipSender
        }));
        services.AddHttpClient(gateway == "voicebip" ? "SmsBridge.Voicebip" : "SmsBridge.EsmsAfrica")
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();

        var result = await sandbox.SendAsync(new SandboxMessage(gateway, Recipient, Message),
            new DefaultHttpContext { RequestServices = provider }, CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        var actual = JsonSerializer.SerializeToElement(Assert.IsAssignableFrom<IValueHttpResult>(result).Value,
            JsonSerializerOptions.Web);
        Assert.True(JsonElement.DeepEquals(fixture.GetProperty("result"), actual), actual.ToString());
        Assert.Equal(1, handler.Requests);
    }

    [Theory]
    [InlineData("voicebip", Recipient, Message)]
    [InlineData("esms-africa", "07700900001", Message)]
    [InlineData("esms-africa", Recipient, " ")]
    public async Task RejectsUnconfiguredGatewayOrInvalidMessage(string gateway, string recipient, string message)
    {
        var sandbox = SandboxGateways.Register(new ServiceCollection(), Configuration(new Dictionary<string, string?>
        {
            ["Sandbox:EsmsAfrica:ApiKey"] = "esms_test_example"
        }));

        var result = await sandbox.SendAsync(new SandboxMessage(gateway, recipient, message),
            new DefaultHttpContext(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
    }

    [Theory]
    [InlineData("Sandbox:EsmsAfrica:ApiKey", "esms_live_example")]
    [InlineData("Sandbox:Voicebip:ApiKey", "pk_live_example")]
    public void RejectsLiveKeysWithoutEchoingThem(string key, string value)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => SandboxGateways.Register(
            new ServiceCollection(), Configuration(new Dictionary<string, string?> { [key] = value })));

        Assert.DoesNotContain(value, exception.Message);
    }

    [Fact]
    public void RequiresSandboxSenderForVoicebip()
    {
        Assert.Throws<InvalidOperationException>(() => SandboxGateways.Register(
            new ServiceCollection(), Configuration(new Dictionary<string, string?>
            {
                ["Sandbox:Voicebip:ApiKey"] = "pk_test_example",
                ["Sandbox:Voicebip:AgentId"] = "sandbox-agent",
                ["Sandbox:Voicebip:From"] = "+2348010001234"
            })));
    }

    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private sealed class SandboxHttpHandler(string gateway, JsonElement fixture) : HttpMessageHandler
    {
        internal int Requests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requests++;
            Assert.Equal(HttpMethod.Post, request.Method);
            using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            if (gateway == "voicebip")
            {
                Assert.Equal("https://api.voicebip.com/v1/messages", request.RequestUri!.AbsoluteUri);
                Assert.Equal("Bearer pk_test_example", request.Headers.Authorization!.ToString());
                Assert.Equal("sandbox-agent", payload.RootElement.GetProperty("agent_id").GetString());
                Assert.Equal(VoicebipSender, payload.RootElement.GetProperty("from_number").GetString());
                Assert.Equal(Recipient, payload.RootElement.GetProperty("to_number").GetString());
                Assert.Equal(Message, payload.RootElement.GetProperty("body").GetString());
            }
            else
            {
                Assert.Equal("https://sms.esmsafrica.io/api/messages/send", request.RequestUri!.AbsoluteUri);
                Assert.Equal("Bearer esms_test_example", request.Headers.Authorization!.ToString());
                Assert.Equal(Recipient, payload.RootElement.GetProperty("to").GetString());
                Assert.Equal(Message, payload.RootElement.GetProperty("text").GetString());
            }
            return new HttpResponseMessage((HttpStatusCode)fixture.GetProperty("httpStatus").GetInt32())
            {
                Content = new StringContent(fixture.GetProperty("response").GetRawText())
            };
        }
    }
}
