using System.Text.RegularExpressions;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Options;

namespace SmsBridge.Playground;

internal sealed class SandboxGateways(string[] names)
{
    internal const string EsmsAfrica = "esms-africa";
    internal const string Voicebip = "voicebip";

    internal IReadOnlyList<string> Names { get; } = names;

    internal static SandboxGateways Register(IServiceCollection services, IConfiguration configuration)
    {
        var esmsKey = configuration["Sandbox:EsmsAfrica:ApiKey"];
        var voicebipKey = configuration["Sandbox:Voicebip:ApiKey"];
        var voicebipAgent = configuration["Sandbox:Voicebip:AgentId"];
        var voicebipSender = configuration["Sandbox:Voicebip:From"];

        ValidateTestKey(esmsKey, "esms_test_", "eSMS Africa");
        ValidateTestKey(voicebipKey, "pk_test_", "Voicebip");
        if (voicebipKey is not null &&
            (string.IsNullOrWhiteSpace(voicebipAgent) ||
            !Regex.IsMatch(voicebipSender ?? "", @"\A\+234800000[0-9]{4}\z")))
        {
            throw new InvalidOperationException("Voicebip requires a sandbox agent ID and an SMS-enabled sender from the +234800000xxxx test pool.");
        }

        var providers = new Dictionary<string, SmsProviderOptions>();
        if (esmsKey is not null)
            providers.Add(EsmsAfrica, new SmsProviderOptions { Type = SmsProviderType.EsmsAfrica });
        if (voicebipKey is not null)
            providers.Add(Voicebip, new SmsProviderOptions { Type = SmsProviderType.Voicebip });

        if (providers.Count == 0)
            return new SandboxGateways([]);

        var sdk = services.AddSmsBridge(options =>
        {
            options.DefaultProvider = providers.Keys.First();
            options.Providers = providers;
        });

        if (esmsKey is not null)
            sdk.UseEsmsAfrica(EsmsAfrica, options =>
            {
                options.ApiKey = esmsKey;
                options.From = configuration["Sandbox:EsmsAfrica:From"];
            });
        if (voicebipKey is not null)
            sdk.UseVoicebip(Voicebip, options =>
            {
                options.ApiKey = voicebipKey;
                options.AgentId = voicebipAgent;
                options.From = voicebipSender;
            });

        return new SandboxGateways([.. providers.Keys]);
    }

    internal async Task<IResult> SendAsync(SandboxMessage request, HttpContext context, CancellationToken cancellationToken)
    {
        if (request.Gateway is null || !Names.Contains(request.Gateway))
            return Results.BadRequest(new { error = "Choose a configured sandbox gateway." });

        if (!Regex.IsMatch(request.Recipient ?? "", @"\A\+[1-9][0-9]{6,14}\z") ||
            string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > 320)
        {
            return Results.BadRequest(new { error = "Enter an E.164 recipient and a message of up to 320 characters." });
        }

        var client = context.RequestServices.GetRequiredService<ISmsClient>();
        var result = await client.SendAsync(new SmsMessage
        {
            Provider = request.Gateway,
            To = request.Recipient!,
            Body = request.Message
        }, cancellationToken);

        return Results.Ok(new
        {
            result.Success,
            Status = result.Status.ToString(),
            result.ProviderMessageId,
            result.ErrorCode,
            result.MayHaveBeenAccepted
        });
    }

    private static void ValidateTestKey(string? key, string prefix, string provider)
    {
        if (key is not null && (!key.StartsWith(prefix, StringComparison.Ordinal) ||
            key.Length == prefix.Length || key.Any(char.IsWhiteSpace) || key.Any(char.IsControl)))
        {
            throw new InvalidOperationException($"{provider} requires a sandbox API key starting with {prefix}.");
        }
    }
}

internal sealed record SandboxMessage(string? Gateway, string? Recipient, string? Message);
