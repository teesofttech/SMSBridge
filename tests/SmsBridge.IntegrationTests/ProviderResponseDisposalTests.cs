using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;

namespace SmsBridge.IntegrationTests;

public sealed class ProviderResponseDisposalTests
{
    public static IEnumerable<object[]> ResponseCases()
    {
        var providers = new (SmsProviderType Type, string Settings, string Response)[]
        {
            (SmsProviderType.Twilio, "AccountSid=ACtest|AuthToken=token|From=+15551234567", """{"sid":"SM123","status":"queued"}"""),
            (SmsProviderType.Vonage, "ApiKey=key|ApiSecret=secret|From=SmsBridge", """{"messages":[{"status":"0","message-id":"V123"}]}"""),
            (SmsProviderType.Plivo, "AuthId=auth-id|AuthToken=token|From=SmsBridge", """{"message_uuid":["P123"]}"""),
            (SmsProviderType.Sinch, "ServicePlanId=plan|ApiToken=token|From=SmsBridge", """{"id":"S123"}"""),
            (SmsProviderType.Telnyx, "ApiKey=key|From=+15551234567", """{"data":{"id":"T123","to":[{"status":"queued"}]}}""")
        };
        foreach (var (type, settings, response) in providers)
        {
            yield return [type, settings, response, 200, false];
            yield return [type, settings, "{}", 400, false];
            yield return [type, settings, response, 200, true];
        }
    }

    [Theory]
    [MemberData(nameof(ResponseCases))]
    public async Task SendAsync_DisposesResponseAndContentBeforeReturningOrThrowing(
        SmsProviderType type, string settings, string body, int status, bool invalidCharset)
    {
        var content = new TrackingContent(body);
        if (invalidCharset) content.Headers.ContentType!.CharSet = "unsupported-disposal-test-charset";
        var response = new TrackingResponse((HttpStatusCode)status) { Content = content };
        using var handler = new MockHttpMessageHandler();
        handler.When("*").Respond(_ => response);
        var values = new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = "primary",
            ["SmsBridge:Providers:primary:Type"] = type.ToString()
        };
        foreach (var pair in settings.Split('|').Select(value => value.Split('=', 2)))
            values[$"SmsBridge:Providers:primary:{pair[0]}"] = pair[1];
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSmsBridge(configuration.GetSection("SmsBridge"));
        services.AddHttpClient("SmsBridge." + type).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var serviceProvider = services.BuildServiceProvider();
        var provider = serviceProvider.GetServices<ISmsProvider>().Single();
        var send = () => provider.SendAsync(new SmsMessage { To = "+447700900001", Body = "Hi" });

        if (invalidCharset)
            await send.Should().ThrowAsync<InvalidOperationException>();
        else
            (await send()).Success.Should().Be(status == 200);

        // Assert before disposing the service provider or HTTP handler, which could hide a leak.
        response.WasDisposed.Should().BeTrue();
        content.WasDisposed.Should().BeTrue();
    }

    private sealed class TrackingResponse(HttpStatusCode status) : HttpResponseMessage(status)
    {
        public bool WasDisposed { get; private set; }
        protected override void Dispose(bool disposing)
        {
            if (disposing) WasDisposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class TrackingContent(string body) : StringContent(body, Encoding.UTF8, "application/json")
    {
        public bool WasDisposed { get; private set; }
        protected override void Dispose(bool disposing)
        {
            if (disposing) WasDisposed = true;
            base.Dispose(disposing);
        }
    }
}
