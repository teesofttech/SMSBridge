using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SmsBridge.Abstractions;
using SmsBridge.Options;
using SmsBridge.Routing;
using SmsBridge.Validation;
using SmsBridge.Webhooks;

namespace SmsBridge.DependencyInjection;

public static class SmsBridgeServiceCollectionExtensions
{
    // Keep configuration binding and registration-source tracking consistent across providers.
    private static readonly IReadOnlyDictionary<SmsProviderType,
        Action<SmsBridgeBuilder, string, IConfigurationSection>> ProviderRegistrations
        = new Dictionary<SmsProviderType, Action<SmsBridgeBuilder, string, IConfigurationSection>>
        {
            [SmsProviderType.Twilio] = static (builder, name, section) =>
                builder.UseTwilio(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Vonage] = static (builder, name, section) =>
                builder.UseVonage(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.MessageBird] = static (builder, name, section) =>
                builder.UseMessageBird(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.AwsSns] = static (builder, name, section) =>
                builder.UseAwsSns(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Infobip] = static (builder, name, section) =>
                builder.UseInfobip(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Arkesel] = static (builder, name, section) =>
                builder.UseArkesel(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.SevenIo] = static (builder, name, section) =>
                builder.UseSevenIo(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Textmagic] = static (builder, name, section) =>
                builder.UseTextmagic(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Esendex] = static (builder, name, section) =>
                builder.UseEsendex(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.LinkMobility] = static (builder, name, section) =>
                builder.UseLinkMobility(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Exotel] = static (builder, name, section) =>
                builder.UseExotel(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.XCall] = static (builder, name, section) =>
                builder.UseXCall(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Jusibe] = static (builder, name, section) =>
                builder.UseJusibe(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Mesaj] = static (builder, name, section) =>
                builder.UseMesaj(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Voicebip] = static (builder, name, section) =>
                builder.UseVoicebip(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.KudiSms] = static (builder, name, section) =>
                builder.UseKudiSms(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Sendexa] = static (builder, name, section) =>
                builder.UseSendexa(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.EsmsAfrica] = static (builder, name, section) =>
                builder.UseEsmsAfrica(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.CelcomAfrica] = static (builder, name, section) =>
                builder.UseCelcomAfrica(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.NextSms] = static (builder, name, section) =>
                builder.UseNextSms(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.WinSms] = static (builder, name, section) =>
                builder.UseWinSms(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.ClickSend] = static (builder, name, section) =>
                builder.UseClickSend(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.CmCom] = static (builder, name, section) =>
                builder.UseCmCom(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.BulkSms] = static (builder, name, section) =>
                builder.UseBulkSms(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Taqnyat] = static (builder, name, section) =>
                builder.UseTaqnyat(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Cequens] = static (builder, name, section) =>
                builder.UseCequens(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.D7Networks] = static (builder, name, section) =>
                builder.UseD7Networks(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Kaleyra] = static (builder, name, section) =>
                builder.UseKaleyra(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Msg91] = static (builder, name, section) =>
                builder.UseMsg91(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.RouteMobile] = static (builder, name, section) =>
                builder.UseRouteMobile(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Didww] = static (builder, name, section) =>
                builder.UseDidww(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Semaphore] = static (builder, name, section) =>
                builder.UseSemaphore(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.SmsPortal] = static (builder, name, section) =>
                builder.UseSmsPortal(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Sendly] = static (builder, name, section) =>
                builder.UseSendly(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Telerivet] = static (builder, name, section) =>
                builder.UseTelerivet(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Gupshup] = static (builder, name, section) =>
                builder.UseGupshup(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Bandwidth] = static (builder, name, section) =>
                builder.UseBandwidth(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Hubtel] = static (builder, name, section) =>
                builder.UseHubtel(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.GatewayApi] = static (builder, name, section) =>
                builder.UseGatewayApi(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.FortySixElks] = static (builder, name, section) =>
                builder.UseFortySixElks(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.BulkSmsNigeria] = static (builder, name, section) =>
                builder.UseBulkSmsNigeria(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.MultiTexter] = static (builder, name, section) =>
                builder.UseMultiTexter(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.TheSmsWorks] = static (builder, name, section) =>
                builder.UseTheSmsWorks(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.FireText] = static (builder, name, section) =>
                builder.UseFireText(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.SignalWire] = static (builder, name, section) =>
                builder.UseSignalWire(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Telesign] = static (builder, name, section) =>
                builder.UseTelesign(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Sendchamp] = static (builder, name, section) =>
                builder.UseSendchamp(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.SmsBoosting] = static (builder, name, section) =>
                builder.UseSmsBoosting(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Clickatell] = static (builder, name, section) =>
                builder.UseClickatell(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.SmsLive247] = static (builder, name, section) =>
                builder.UseSmsLive247(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Eudor] = static (builder, name, section) =>
                builder.UseEudor(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Sendozi] = static (builder, name, section) =>
                builder.UseSendozi(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Orange] = static (builder, name, section) =>
                builder.UseOrange(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Advanta] = static (builder, name, section) =>
                builder.UseAdvanta(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.SmsLeopard] = static (builder, name, section) =>
                builder.UseSmsLeopard(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.OnfonMedia] = static (builder, name, section) =>
                builder.UseOnfonMedia(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.MNotify] = static (builder, name, section) =>
                builder.UseMNotify(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.WigalFrog] = static (builder, name, section) =>
                builder.UseWigalFrog(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Textbelt] = static (builder, name, section) =>
                builder.UseTextbelt(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Beem] = static (builder, name, section) =>
                builder.UseBeem(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Termii] = static (builder, name, section) =>
                builder.UseTermii(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Unifonic] = static (builder, name, section) =>
                builder.UseUnifonic(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Sinch] = static (builder, name, section) =>
                builder.UseSinch(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Plivo] = static (builder, name, section) =>
                builder.UsePlivo(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.Telnyx] = static (builder, name, section) =>
                builder.UseTelnyx(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.SmartSms] = static (builder, name, section) =>
                builder.UseSmartSms(name, config => BindProviderConfiguration(section, config)),
            [SmsProviderType.AfricasTalking] = static (builder, name, section) =>
                builder.UseAfricasTalking(name, config => BindProviderConfiguration(section, config))
        };

    /// <summary>
    /// Registers SMSBridge and its configured providers from a configuration section.
    /// </summary>
    /// <example>
    /// builder.Services.AddSmsBridge(builder.Configuration.GetSection("SmsBridge"));
    /// </example>
    public static SmsBridgeBuilder AddSmsBridge(
        this IServiceCollection services,
        IConfigurationSection configuration)
    {
        services.Configure<SmsBridgeOptions>(configuration);
        RegisterCore(services);

        var builder = new SmsBridgeBuilder(services);
        RegisterConfiguredProviders(builder, configuration);
        return builder;
    }

    /// <summary>
    /// Registers SMSBridge with inline code configuration.
    /// </summary>
    public static SmsBridgeBuilder AddSmsBridge(
        this IServiceCollection services,
        Action<SmsBridgeOptions> configure)
    {
        services.Configure(configure);
        RegisterCore(services);
        return new SmsBridgeBuilder(services);
    }

    private static void RegisterCore(IServiceCollection services)
    {
        services.AddSingleton<IValidateOptions<SmsBridgeOptions>, SmsBridgeOptionsValidator>();

        services.AddSingleton<FailoverSmsProviderRouter>();
        services.AddSingleton<ISmsProviderRouter>(sp => sp.GetRequiredService<FailoverSmsProviderRouter>());

        services.AddSingleton<ISmsClient, SmsClient>();

        // Webhook parsers
        services.AddSingleton<ISmsWebhookParser, TwilioWebhookParser>();
        services.AddSingleton<ISmsWebhookParser, VonageWebhookParser>();
        services.AddSingleton<ISmsWebhookParser, PlivoWebhookParser>();
        services.AddSingleton<ISmsWebhookParser, SinchWebhookParser>();
        services.AddSingleton<ISmsWebhookParser, TelnyxWebhookParser>();
        services.AddSingleton<SmsWebhookParserResolver>();
    }

    private static void RegisterConfiguredProviders(
        SmsBridgeBuilder builder,
        IConfigurationSection configuration)
    {
        foreach (var providerSection in configuration.GetSection(nameof(SmsBridgeOptions.Providers)).GetChildren())
        {
            var typeValue = providerSection[nameof(SmsProviderOptions.Type)];
            if (!Enum.TryParse<SmsProviderType>(typeValue, ignoreCase: true, out var providerType) ||
                providerType == SmsProviderType.Unknown ||
                !Enum.IsDefined(providerType))
            {
                throw new SmsBridgeException(
                    $"SMS provider '{providerSection.Key}' has an unknown or missing Type '{typeValue}'.");
            }

            RegisterConfiguredProvider(builder, providerSection, providerType);
        }
    }

    private static void RegisterConfiguredProvider(
        SmsBridgeBuilder builder,
        IConfigurationSection providerSection,
        SmsProviderType providerType)
    {
        var name = providerSection.Key;

        // Preserve previous behavior: throw a descriptive exception when
        // a provider type is not supported by registration.
        if (!ProviderRegistrations.TryGetValue(providerType, out var register))
        {
            throw new SmsBridgeException(
                $"SMS provider '{name}' uses unsupported Type '{providerType}'.");
        }

        builder.RegisterConfiguredProvider(() => register(builder, name, providerSection));
    }

    private static void BindProviderConfiguration<TConfig>(
        IConfigurationSection providerSection,
        TConfig config)
        where TConfig : class
    {
        providerSection.Bind(config);
        providerSection.GetSection(nameof(SmsProviderOptions.Settings)).Bind(config);
    }
}
