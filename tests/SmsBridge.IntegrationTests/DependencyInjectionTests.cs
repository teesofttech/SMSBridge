using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;
using SmsBridge.Internal.Http;
using SmsBridge.Options;
using SmsBridge.Routing;
using SmsBridge.Webhooks;

namespace SmsBridge.IntegrationTests;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void ConfigurationSection_RegistersProviderFromSettingsSubsection()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SmsBridge:DefaultProvider"] = "twilio",
                ["SmsBridge:Providers:twilio:Type"] = "Twilio",
                ["SmsBridge:Providers:twilio:Settings:AccountSid"] = "ACtest",
                ["SmsBridge:Providers:twilio:Settings:AuthToken"] = "token",
                ["SmsBridge:Providers:twilio:Settings:From"] = "+15551234567"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(configuration.GetSection("SmsBridge"));

        var provider = services.BuildServiceProvider().GetServices<ISmsProvider>().Single();
        provider.Name.Should().Be("twilio");
        provider.Type.Should().Be(SmsProviderType.Twilio);
    }

    [Theory]
    [InlineData(SmsProviderType.Twilio, "AccountSid=ACtest|AuthToken=token|From=+15551234567")]
    [InlineData(SmsProviderType.Vonage, "ApiKey=key|ApiSecret=secret|From=SmsBridge")]
    [InlineData(SmsProviderType.MessageBird, "AccessKey=key|From=SmsBridge")]
    [InlineData(SmsProviderType.AwsSns, "AccessKeyId=key|SecretAccessKey=secret|Region=eu-west-2")]
    [InlineData(SmsProviderType.Infobip, "ApiKey=key|BaseUrl=https://example.api.infobip.com|From=SmsBridge")]
    [InlineData(SmsProviderType.Termii, "ApiKey=key|From=SmsBridge")]
    [InlineData(SmsProviderType.Arkesel, "ApiKey=key|Sender=SmsBridge")]
    [InlineData(SmsProviderType.SevenIo, "ApiKey=key|From=SmsBridge")]
    [InlineData(SmsProviderType.Textmagic, "Username=user|ApiKey=key|From=SmsBridge")]
    [InlineData(SmsProviderType.Esendex, "Username=user@example.com|Password=secret|AccountReference=EX0000000")]
    [InlineData(SmsProviderType.LinkMobility, "Username=user|Password=secret|PlatformId=platform|PlatformPartnerId=partner|From=SmsBridge|BaseUrl=https://eu.linkmobility.io/")]
    [InlineData(SmsProviderType.Exotel, "AccountSid=account|ApiKey=key|AuthToken=token|From=EXOTEL|Region=Mumbai")]
    [InlineData(SmsProviderType.XCall, "AuthToken=dGVzdDp0b2tlbg==|From=SmsBridge")]
    [InlineData(SmsProviderType.Jusibe, "PublicKey=key|AccessToken=token|From=SmsBridge")]
    [InlineData(SmsProviderType.Mesaj, "ApiKey=key|From=SmsBridge|MessageType=Transactional")]
    [InlineData(SmsProviderType.Voicebip, "ApiKey=pk_test_example|AgentId=agt_example|From=+2348000001000")]
    [InlineData(SmsProviderType.KudiSms, "ApiKey=key|From=SmsBridge")]
    [InlineData(SmsProviderType.Sendexa, "AuthToken=fixture|From=SmsBridge")]
    [InlineData(SmsProviderType.EsmsAfrica, "ApiKey=key")]
    [InlineData(SmsProviderType.CelcomAfrica, "ApiKey=key|PartnerId=123|From=SmsBridge")]
    [InlineData(SmsProviderType.NextSms, "ApiToken=key|From=SmsBridge")]
    [InlineData(SmsProviderType.WinSms, "ApiKey=key|MaxSegments=2")]
    [InlineData(SmsProviderType.Beem, "ApiKey=key|SecretKey=secret|SenderId=MyApp")]
    [InlineData(SmsProviderType.ClickSend, "Username=user|ApiKey=key|From=MyApp")]
    [InlineData(SmsProviderType.CmCom, "ProductToken=11111111-2222-3333-4444-555555555555|From=MyApp")]
    [InlineData(SmsProviderType.BulkSms, "TokenId=token-id|TokenSecret=secret|From=MyApp")]
    [InlineData(SmsProviderType.Taqnyat, "BearerToken=token|From=MyApp")]
    [InlineData(SmsProviderType.Cequens, "ApiToken=fixture|From=MyApp")]
    [InlineData(SmsProviderType.D7Networks, "ApiToken=fixture|From=MyApp")]
    [InlineData(SmsProviderType.Kaleyra, "Sid=HXfixtureEU|ApiKey=key|From=MyApp|Region=Europe|MessageType=DEFAULT|CallbackProfileId=EU-fixture")]
    [InlineData(SmsProviderType.Msg91, "AuthKey=fixture|TemplateId=template|BodyVariable=VAR1")]
    [InlineData(SmsProviderType.RouteMobile, "Username=user|Password=secret|From=MyApp")]
    [InlineData(SmsProviderType.Didww, "Username=user|Password=secret|From=12025550100")]
    [InlineData(SmsProviderType.Semaphore, "ApiKey=key")]
    [InlineData(SmsProviderType.Semaphore, "ApiKey=key|SenderName=MyApp")]
    [InlineData(SmsProviderType.SmsPortal, "ClientId=client|ApiSecret=secret|From=MYAPP")]
    [InlineData(SmsProviderType.Sendly, "ApiKey=pk.secret|SenderId=MyApp")]
    [InlineData(SmsProviderType.Sendly, "ApiKey=pk.secret|SenderId=MyApp|Route=PROMOTIONAL")]
    [InlineData(SmsProviderType.Telerivet, "ApiKey=key|ProjectId=PJ123")]
    [InlineData(SmsProviderType.Telerivet, "ApiKey=key|ProjectId=PJ123|RouteId=RT456")]
    [InlineData(SmsProviderType.Gupshup, "UserId=2000123456|Password=secret|From=MYAPP")]
    [InlineData(SmsProviderType.Bandwidth, "AccountId=9900000|ClientId=client|ClientSecret=secret|ApplicationId=app|From=+15551113333")]
    [InlineData(SmsProviderType.Hubtel, "ClientId=id|ClientSecret=secret|From=MyApp")]
    [InlineData(SmsProviderType.GatewayApi, "ApiToken=fixture|From=MyApp")]
    [InlineData(SmsProviderType.GatewayApi, "ApiToken=fixture|From=MyApp|BaseUrl=https://messaging.gatewayapi.eu")]
    [InlineData(SmsProviderType.FortySixElks, "ApiUsername=u0123|ApiPassword=secret|From=MyApp")]
    [InlineData(SmsProviderType.FortySixElks, "ApiUsername=u0123|ApiPassword=secret|From=+46700000000|CallbackUrl=https://example.com/elks")]
    [InlineData(SmsProviderType.BulkSmsNigeria, "ApiToken=token|From=SMSBridge")]
    [InlineData(SmsProviderType.BulkSmsNigeria, "ApiToken=token|From=SMSBridge|Gateway=otp|UseSandbox=true")]
    [InlineData(SmsProviderType.MultiTexter, "Email=a@example.com|Password=secret|SenderName=SMSBridge")]
    [InlineData(SmsProviderType.TheSmsWorks, "JwtToken=JWT fixture|Sender=SMSBridge")]
    [InlineData(SmsProviderType.FireText, "ApiKey=key|From=SMSBridge")]
    [InlineData(SmsProviderType.SignalWire, "SpaceName=acme|ProjectId=project-id|ApiToken=token|From=+15551234567")]
    [InlineData(SmsProviderType.Telesign, "CustomerId=customer|ApiKey=key")]
    [InlineData(SmsProviderType.Sendchamp, "ApiKey=key|Sender=Sendchamp|Route=dnd")]
    [InlineData(SmsProviderType.SmsBoosting, "ApiKey=key|From=MyApp")]
    [InlineData(SmsProviderType.Clickatell, "ApiKey=key")]
    [InlineData(SmsProviderType.SmsLive247, "ApiKey=key|SenderId=MyBrand")]
    [InlineData(SmsProviderType.Eudor, "BaseUrl=https://api.example.com|ApiKey=key|SenderId=MyBrand")]
    [InlineData(SmsProviderType.Sendozi, "ApiKey=key|Sender=MyBrand|Route=transactional")]
    [InlineData(SmsProviderType.Orange, "ClientId=id|ClientSecret=secret|SenderAddress=tel:+2250000")]
    [InlineData(SmsProviderType.Advanta, "ApiKey=key|PartnerId=1234|Shortcode=ADVANTA")]
    [InlineData(SmsProviderType.SmsLeopard, "ApiKey=key|ApiSecret=secret|Source=MyBrand")]
    [InlineData(SmsProviderType.OnfonMedia, "AccessKey=access|ApiKey=key|ClientId=client|SenderId=MyBrand")]
    [InlineData(SmsProviderType.MNotify, "ApiKey=key|Sender=MyApp")]
    [InlineData(SmsProviderType.WigalFrog, "ApiKey=key|Username=user|SenderId=MyApp")]
    [InlineData(SmsProviderType.Textbelt, "ApiKey=key")]
    [InlineData(SmsProviderType.Textbelt, "ApiKey=key|Sender=MyApp")]
    [InlineData(SmsProviderType.Unifonic, "AppSid=app-sid|From=SmsBridge")]
    [InlineData(SmsProviderType.Sinch, "ServicePlanId=plan-id|ApiToken=token|From=SmsBridge")]
    [InlineData(SmsProviderType.Plivo, "AuthId=auth-id|AuthToken=token|From=SmsBridge")]
    [InlineData(SmsProviderType.Telnyx, "ApiKey=key|From=+15551234567")]
    [InlineData(SmsProviderType.SmartSms, "Token=token|From=SmsBridge")]
    [InlineData(SmsProviderType.AfricasTalking, "Username=user|ApiKey=key")]
    public void ConfigurationSection_RegistersConfiguredProvider(
        SmsProviderType providerType,
        string serialisedSettings)
    {
        const string providerName = "primary";
        var settings = new Dictionary<string, string?>
        {
            ["SmsBridge:DefaultProvider"] = providerName,
            [$"SmsBridge:Providers:{providerName}:Type"] = providerType.ToString()
        };
        foreach (var setting in serialisedSettings.Split('|'))
        {
            var pair = setting.Split('=', 2);
            settings[$"SmsBridge:Providers:{providerName}:{pair[0]}"] = pair[1];
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(configuration.GetSection("SmsBridge"));

        var serviceProvider = services.BuildServiceProvider();
        var providers = serviceProvider.GetServices<ISmsProvider>().ToArray();

        providers.Should().ContainSingle();
        providers[0].Name.Should().Be(providerName);
        providers[0].Type.Should().Be(providerType);

        var router = serviceProvider.GetRequiredService<FailoverSmsProviderRouter>();
        var resolvedProvider = router.Resolve(new SmsRoutingContext
        {
            Message = new SmsMessage { To = "+15551234567", Body = "Test" }
        });
        resolvedProvider.Should().BeSameAs(providers[0]);
    }

    [Fact]
    public void ConfigurationSection_WithFluentProviderOfSameName_UsesFluentRegistration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SmsBridge:DefaultProvider"] = "primary",
                ["SmsBridge:Providers:primary:Type"] = "Twilio",
                ["SmsBridge:Providers:primary:AccountSid"] = "ACtest",
                ["SmsBridge:Providers:primary:AuthToken"] = "token",
                ["SmsBridge:Providers:primary:From"] = "+15551234567"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(configuration.GetSection("SmsBridge"))
            .UseVonage("PRIMARY", options =>
            {
                options.ApiKey = "key";
                options.ApiSecret = "secret";
                options.From = "SmsBridge";
            });

        var serviceProvider = services.BuildServiceProvider();
        var providers = serviceProvider.GetServices<ISmsProvider>().ToArray();

        providers.Should().ContainSingle();
        providers[0].Name.Should().Be("PRIMARY");
        providers[0].Type.Should().Be(SmsProviderType.Vonage);

        var router = serviceProvider.GetRequiredService<FailoverSmsProviderRouter>();
        router.Resolve(new SmsRoutingContext
        {
            Message = new SmsMessage { To = "+15551234567", Body = "Test" }
        }).Should().BeSameAs(providers[0]);
    }

    [Fact]
    public void ConfigurationSection_WithEquivalentFluentProvider_RegistersOneProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SmsBridge:DefaultProvider"] = "twilio",
                ["SmsBridge:Providers:twilio:Type"] = "Twilio",
                ["SmsBridge:Providers:twilio:AccountSid"] = "ACconfigured",
                ["SmsBridge:Providers:twilio:AuthToken"] = "configured-token",
                ["SmsBridge:Providers:twilio:From"] = "+15551234567"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(configuration.GetSection("SmsBridge"))
            .UseTwilio("twilio", options =>
            {
                options.AccountSid = "ACexplicit";
                options.AuthToken = "explicit-token";
                options.From = "+15557654321";
            });

        using var serviceProvider = services.BuildServiceProvider();

        serviceProvider.GetServices<ISmsProvider>().Should().ContainSingle();
        serviceProvider.GetRequiredService<ISmsClient>().Should().NotBeNull();
    }

    [Fact]
    public void FluentProvider_WithDuplicateName_ThrowsDescriptiveSmsBridgeException()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var builder = services.AddSmsBridge(options =>
        {
            options.DefaultProvider = "primary";
            options.Providers["primary"] = new SmsProviderOptions { Type = SmsProviderType.Twilio };
        });
        builder.UseTwilio("primary", options =>
        {
            options.AccountSid = "ACtest";
            options.AuthToken = "token";
            options.From = "+15551234567";
        });

        var act = () => builder.UseVonage("PRIMARY", options =>
        {
            options.ApiKey = "key";
            options.ApiSecret = "secret";
            options.From = "SmsBridge";
        });

        act.Should().Throw<SmsBridgeException>()
            .WithMessage("*already been registered explicitly*case-insensitive*");
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "twilio";
                opts.Providers["twilio"] = new SmsProviderOptions { Type = SmsProviderType.Twilio };
            })
            .UseTwilio("twilio", o =>
            {
                o.AccountSid = "ACtest";
                o.AuthToken = "token";
                o.From = "+15551234567";
            });

        var provider = services.BuildServiceProvider();

        var client = provider.GetService<ISmsClient>();
        client.Should().NotBeNull();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithAwsSns()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "aws";
                opts.Providers["aws"] = new SmsProviderOptions { Type = SmsProviderType.AwsSns };
            })
            .UseAwsSns("aws", o =>
            {
                o.AccessKeyId = "AKIDEXAMPLE";
                o.SecretAccessKey = "secret";
                o.Region = "eu-west-2";
                o.SenderId = "SmsBridge";
            });

        var provider = services.BuildServiceProvider();

        var client = provider.GetService<ISmsClient>();
        client.Should().NotBeNull();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithUnifonic()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "unifonic";
                opts.Providers["unifonic"] = new SmsProviderOptions { Type = SmsProviderType.Unifonic };
            })
            .UseUnifonic("unifonic", o =>
            {
                o.AppSid = "test-app-sid";
                o.From = "SmsBridge";
            });

        var provider = services.BuildServiceProvider();

        var client = provider.GetService<ISmsClient>();
        client.Should().NotBeNull();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithAfricasTalking()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "africas-talking";
                opts.Providers["africas-talking"] = new SmsProviderOptions { Type = SmsProviderType.AfricasTalking };
            })
            .UseAfricasTalking("africas-talking", o =>
            {
                o.Username = "test-username";
                o.ApiKey = "test-api-key";
                o.From = "SmsBridge";
            });

        var provider = services.BuildServiceProvider();

        var client = provider.GetService<ISmsClient>();
        client.Should().NotBeNull();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithTelnyx()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "telnyx";
                opts.Providers["telnyx"] = new SmsProviderOptions { Type = SmsProviderType.Telnyx };
            })
            .UseTelnyx("telnyx", o =>
            {
                o.ApiKey = "KEY01234567890_test";
                o.From = "+15551234567";
            });

        var provider = services.BuildServiceProvider();

        var client = provider.GetService<ISmsClient>();
        client.Should().NotBeNull();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithPlivo()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "plivo";
                opts.Providers["plivo"] = new SmsProviderOptions { Type = SmsProviderType.Plivo };
            })
            .UsePlivo("plivo", o =>
            {
                o.AuthId = "MATEST000000000000000";
                o.AuthToken = "test-token";
                o.From = "SmsBridge";
            });

        var provider = services.BuildServiceProvider();

        var client = provider.GetService<ISmsClient>();
        client.Should().NotBeNull();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithSinch()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "sinch";
                opts.Providers["sinch"] = new SmsProviderOptions { Type = SmsProviderType.Sinch };
            })
            .UseSinch("sinch", o =>
            {
                o.ServicePlanId = "plan-123";
                o.ApiToken = "test-token";
                o.From = "SmsBridge";
            });

        var provider = services.BuildServiceProvider();

        var client = provider.GetService<ISmsClient>();
        client.Should().NotBeNull();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithMessageBird()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "messagebird";
                opts.Providers["messagebird"] = new SmsProviderOptions
                {
                    Type = SmsProviderType.MessageBird
                };
            })
            .UseMessageBird("messagebird", o =>
            {
                o.AccessKey = "test-access-key";
                o.From = "SmsBridge";
            });

        var provider = services.BuildServiceProvider();

        var client = provider.GetService<ISmsClient>();
        client.Should().NotBeNull();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithInfobip()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "infobip";
                opts.Providers["infobip"] = new SmsProviderOptions
                {
                    Type = SmsProviderType.Infobip
                };
            })
            .UseInfobip("infobip", o =>
            {
                o.ApiKey = "test-api-key";
                o.BaseUrl = "https://example.api.infobip.com";
                o.From = "SmsBridge";
            });

        var provider = services.BuildServiceProvider();

        var client = provider.GetService<ISmsClient>();
        client.Should().NotBeNull();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithSmartSms()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "smart-sms";
                opts.Providers["smart-sms"] = new SmsProviderOptions
                {
                    Type = SmsProviderType.SmartSms
                };
            })
            .UseSmartSms("smart-sms", o =>
            {
                o.Token = "test-token";
                o.From = "SmsBridge";
            });

        var provider = services.BuildServiceProvider();

        var client = provider.GetService<ISmsClient>();
        client.Should().NotBeNull();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithTermii()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "termii";
                opts.Providers["termii"] = new SmsProviderOptions
                {
                    Type = SmsProviderType.Termii
                };
            })
            .UseTermii("termii", o =>
            {
                o.ApiKey = "test-api-key";
                o.From = "SmsBridge";
            });

        var provider = services.BuildServiceProvider();

        var client = provider.GetService<ISmsClient>();
        client.Should().NotBeNull();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithDidww()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "didww";
                opts.Providers["didww"] = new SmsProviderOptions { Type = SmsProviderType.Didww };
            })
            .UseDidww("didww", o =>
            {
                o.Username = "user";
                o.Password = "secret";
                o.From = "12025550100";
            });

        var provider = services.BuildServiceProvider();

        provider.GetService<ISmsClient>().Should().NotBeNull();
        provider.GetServices<ISmsProvider>().Should().ContainSingle()
            .Which.Type.Should().Be(SmsProviderType.Didww);
    }

    [Theory]
    [InlineData(null, "secret", "12025550100", "a username without a colon.")]
    [InlineData("user:name", "secret", "12025550100", "a username without a colon.")]
    [InlineData("  ", "secret", "12025550100", "a username without a colon.")]
    [InlineData("user", "", "12025550100", "a password.")]
    [InlineData("user", null, "12025550100", "a password.")]
    [InlineData("user", "secret", " ", "a sender number.")]
    public void UseDidww_WithInvalidSettings_ThrowsDescriptiveSmsBridgeException(
        string? username, string? password, string? from, string expected)
    {
        var builder = new ServiceCollection().AddSmsBridge(opts =>
        {
            opts.DefaultProvider = "didww";
            opts.Providers["didww"] = new SmsProviderOptions { Type = SmsProviderType.Didww };
        });

        var act = () => builder.UseDidww("didww", o =>
        {
            o.Username = username;
            o.Password = password;
            o.From = from;
        });

        act.Should().Throw<SmsBridgeException>()
            .WithMessage($"DIDWW provider 'didww' requires {expected}");
    }

    [Fact]
    public void UseDidww_ConfiguresHttpClientWithoutAutomaticRedirects()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "didww";
                opts.Providers["didww"] = new SmsProviderOptions { Type = SmsProviderType.Didww };
            })
            .UseDidww("didww", o =>
            {
                o.Username = "user";
                o.Password = "secret";
                o.From = "12025550100";
            });
        using var provider = services.BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(HttpClientNames.Didww);
        while (handler is DelegatingHandler delegating)
            handler = delegating.InnerHandler!;

        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithSemaphore()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "semaphore";
                opts.Providers["semaphore"] = new SmsProviderOptions { Type = SmsProviderType.Semaphore };
            })
            .UseSemaphore("semaphore", o =>
            {
                o.ApiKey = "key";
                o.SenderName = "MyApp";
            });

        var provider = services.BuildServiceProvider();

        provider.GetService<ISmsClient>().Should().NotBeNull();
        provider.GetServices<ISmsProvider>().Should().ContainSingle()
            .Which.Type.Should().Be(SmsProviderType.Semaphore);
    }

    [Theory]
    [InlineData(null, "MyApp", "an API key.")]
    [InlineData("", "MyApp", "an API key.")]
    [InlineData("  ", "MyApp", "an API key.")]
    [InlineData("key", " ", "a non-blank sender name when one is set.")]
    public void UseSemaphore_WithInvalidSettings_ThrowsDescriptiveSmsBridgeException(
        string? apiKey, string? senderName, string expected)
    {
        var builder = new ServiceCollection().AddSmsBridge(opts =>
        {
            opts.DefaultProvider = "semaphore";
            opts.Providers["semaphore"] = new SmsProviderOptions { Type = SmsProviderType.Semaphore };
        });

        var act = () => builder.UseSemaphore("semaphore", o =>
        {
            o.ApiKey = apiKey;
            o.SenderName = senderName;
        });

        act.Should().Throw<SmsBridgeException>()
            .WithMessage($"Semaphore provider 'semaphore' requires {expected}");
    }

    [Fact]
    public void UseSemaphore_ConfiguresHttpClientWithoutAutomaticRedirects()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "semaphore";
                opts.Providers["semaphore"] = new SmsProviderOptions { Type = SmsProviderType.Semaphore };
            })
            .UseSemaphore("semaphore", o => o.ApiKey = "key");
        using var provider = services.BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>()
            .CreateHandler(HttpClientNames.Semaphore);
        while (handler is DelegatingHandler delegating)
            handler = delegating.InnerHandler!;

        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithSendly()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "sendly";
                opts.Providers["sendly"] = new SmsProviderOptions { Type = SmsProviderType.Sendly };
            })
            .UseSendly("sendly", o =>
            {
                o.ApiKey = "pk.secret";
                o.SenderId = "MyApp";
            });

        var provider = services.BuildServiceProvider();

        provider.GetService<ISmsClient>().Should().NotBeNull();
        provider.GetServices<ISmsProvider>().Should().ContainSingle()
            .Which.Type.Should().Be(SmsProviderType.Sendly);
    }

    [Theory]
    [InlineData(null, "MyApp", "TRANSACTIONAL", "requires an API key.")]
    [InlineData(" ", "MyApp", "TRANSACTIONAL", "requires an API key.")]
    [InlineData("pk.secret", null, "TRANSACTIONAL", "requires a sender ID.")]
    [InlineData("pk.secret", "MyApp", " ", "requires a route.")]
    [InlineData("pk secret", "MyApp", "TRANSACTIONAL", "API key contains invalid characters.")]
    [InlineData("pk.secret", "MyApp", "transactional", "route must use uppercase letters, such as TRANSACTIONAL.")]
    public void UseSendly_WithInvalidSettings_ThrowsDescriptiveSmsBridgeException(
        string? apiKey, string? senderId, string? route, string expected)
    {
        var builder = new ServiceCollection().AddSmsBridge(opts =>
        {
            opts.DefaultProvider = "sendly";
            opts.Providers["sendly"] = new SmsProviderOptions { Type = SmsProviderType.Sendly };
        });

        var act = () => builder.UseSendly("sendly", o =>
        {
            o.ApiKey = apiKey;
            o.SenderId = senderId;
            o.Route = route;
        });

        act.Should().Throw<SmsBridgeException>().WithMessage($"Sendly provider 'sendly' {expected}");
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithTelerivet()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "telerivet";
                opts.Providers["telerivet"] = new SmsProviderOptions { Type = SmsProviderType.Telerivet };
            })
            .UseTelerivet("telerivet", o =>
            {
                o.ApiKey = "key";
                o.ProjectId = "PJ123";
                o.RouteId = "RT456";
            });

        var provider = services.BuildServiceProvider();

        provider.GetService<ISmsClient>().Should().NotBeNull();
        provider.GetServices<ISmsProvider>().Should().ContainSingle()
            .Which.Type.Should().Be(SmsProviderType.Telerivet);
    }

    [Theory]
    [InlineData(null, "PJ123", null, "requires an API key.")]
    [InlineData("key", null, null, "requires a project ID.")]
    [InlineData("key", " ", null, "requires a project ID.")]
    [InlineData("key:extra", "PJ123", null, "API key contains invalid characters.")]
    [InlineData("key", "PJ/../x", null, "project ID must contain only letters and digits.")]
    [InlineData("key", "PJ123", "", "route ID must contain only letters and digits.")]
    [InlineData("key", "PJ123", "RT 456", "route ID must contain only letters and digits.")]
    public void UseTelerivet_WithInvalidSettings_ThrowsDescriptiveSmsBridgeException(
        string? apiKey, string? projectId, string? routeId, string expected)
    {
        var builder = new ServiceCollection().AddSmsBridge(opts =>
        {
            opts.DefaultProvider = "telerivet";
            opts.Providers["telerivet"] = new SmsProviderOptions { Type = SmsProviderType.Telerivet };
        });

        var act = () => builder.UseTelerivet("telerivet", o =>
        {
            o.ApiKey = apiKey;
            o.ProjectId = projectId;
            o.RouteId = routeId;
        });

        act.Should().Throw<SmsBridgeException>().WithMessage($"Telerivet provider 'telerivet' {expected}");
    }

    [Theory]
    [InlineData(SmsProviderType.Sendly)]
    [InlineData(SmsProviderType.Telerivet)]
    public void SendlyAndTelerivet_ConfigureHttpClientWithoutAutomaticRedirects(SmsProviderType type)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var builder = services.AddSmsBridge(opts =>
        {
            opts.DefaultProvider = "primary";
            opts.Providers["primary"] = new SmsProviderOptions { Type = type };
        });
        string clientName;
        if (type == SmsProviderType.Sendly)
        {
            builder.UseSendly("primary", o => { o.ApiKey = "pk.secret"; o.SenderId = "MyApp"; });
            clientName = HttpClientNames.Sendly;
        }
        else
        {
            builder.UseTelerivet("primary", o => { o.ApiKey = "key"; o.ProjectId = "PJ123"; });
            clientName = HttpClientNames.Telerivet;
        }
        using var provider = services.BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(clientName);
        while (handler is DelegatingHandler delegating)
            handler = delegating.InnerHandler!;

        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithGupshup()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "gupshup";
                opts.Providers["gupshup"] = new SmsProviderOptions { Type = SmsProviderType.Gupshup };
            })
            .UseGupshup("gupshup", o =>
            {
                o.UserId = "2000123456";
                o.Password = "secret";
                o.From = "MYAPP";
            });

        var provider = services.BuildServiceProvider();

        provider.GetService<ISmsClient>().Should().NotBeNull();
        provider.GetServices<ISmsProvider>().Should().ContainSingle()
            .Which.Type.Should().Be(SmsProviderType.Gupshup);
    }

    [Theory]
    [InlineData(null, "secret", "MYAPP", "a user ID.")]
    [InlineData(" ", "secret", "MYAPP", "a user ID.")]
    [InlineData("2000123456", null, "MYAPP", "a password.")]
    [InlineData("2000123456", "", "MYAPP", "a password.")]
    [InlineData("2000123456", "secret", null, "a sender ID.")]
    [InlineData("2000123456", "secret", "  ", "a sender ID.")]
    public void UseGupshup_WithInvalidSettings_ThrowsDescriptiveSmsBridgeException(
        string? userId, string? password, string? from, string expected)
    {
        var builder = new ServiceCollection().AddSmsBridge(opts =>
        {
            opts.DefaultProvider = "gupshup";
            opts.Providers["gupshup"] = new SmsProviderOptions { Type = SmsProviderType.Gupshup };
        });

        var act = () => builder.UseGupshup("gupshup", o =>
        {
            o.UserId = userId;
            o.Password = password;
            o.From = from;
        });

        act.Should().Throw<SmsBridgeException>()
            .WithMessage($"Gupshup provider 'gupshup' requires {expected}");
    }

    [Fact]
    public void UseGupshup_ConfiguresHttpClientWithoutAutomaticRedirects()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "gupshup";
                opts.Providers["gupshup"] = new SmsProviderOptions { Type = SmsProviderType.Gupshup };
            })
            .UseGupshup("gupshup", o =>
            {
                o.UserId = "2000123456";
                o.Password = "secret";
                o.From = "MYAPP";
            });
        using var provider = services.BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>()
            .CreateHandler(HttpClientNames.Gupshup);
        while (handler is DelegatingHandler delegating)
            handler = delegating.InnerHandler!;

        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithSmsPortal()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "smsportal";
                opts.Providers["smsportal"] = new SmsProviderOptions { Type = SmsProviderType.SmsPortal };
            })
            .UseSmsPortal("smsportal", o =>
            {
                o.ClientId = "2000123456";
                o.ApiSecret = "secret";
                o.From = "MYAPP";
            });

        var provider = services.BuildServiceProvider();

        provider.GetService<ISmsClient>().Should().NotBeNull();
        provider.GetServices<ISmsProvider>().Should().ContainSingle()
            .Which.Type.Should().Be(SmsProviderType.SmsPortal);
    }

    [Theory]
    [InlineData(null, "secret", "MYAPP", "a client ID.")]
    [InlineData(" ", "secret", "MYAPP", "a client ID.")]
    [InlineData("2000123456", null, "MYAPP", "an API secret.")]
    [InlineData("2000123456", "", "MYAPP", "an API secret.")]
    [InlineData("2000123456", "secret", null, "a sender ID.")]
    [InlineData("2000123456", "secret", "  ", "a sender ID.")]
    public void UseSmsPortal_WithInvalidSettings_ThrowsDescriptiveSmsBridgeException(
        string? clientId, string? apiSecret, string? from, string expected)
    {
        var builder = new ServiceCollection().AddSmsBridge(opts =>
        {
            opts.DefaultProvider = "smsportal";
            opts.Providers["smsportal"] = new SmsProviderOptions { Type = SmsProviderType.SmsPortal };
        });

        var act = () => builder.UseSmsPortal("smsportal", o =>
        {
            o.ClientId = clientId;
            o.ApiSecret = apiSecret;
            o.From = from;
        });

        act.Should().Throw<SmsBridgeException>()
            .WithMessage($"SMSPortal provider 'smsportal' requires {expected}");
    }

    [Fact]
    public void UseSmsPortal_ConfiguresHttpClientWithoutAutomaticRedirects()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "smsportal";
                opts.Providers["smsportal"] = new SmsProviderOptions { Type = SmsProviderType.SmsPortal };
            })
            .UseSmsPortal("smsportal", o =>
            {
                o.ClientId = "2000123456";
                o.ApiSecret = "secret";
                o.From = "MYAPP";
            });
        using var provider = services.BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>()
            .CreateHandler(HttpClientNames.SmsPortal);
        while (handler is DelegatingHandler delegating)
            handler = delegating.InnerHandler!;

        handler.Should().BeOfType<HttpClientHandler>().Which.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public void BothTwilioAndVonage_CanBeRegisteredTogether()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "twilio";
                opts.EnableFailover = true;
                opts.FailoverProvider = "vonage";
                opts.Providers["twilio"] = new SmsProviderOptions { Type = SmsProviderType.Twilio };
                opts.Providers["vonage"] = new SmsProviderOptions { Type = SmsProviderType.Vonage };
            })
            .UseTwilio("twilio", o =>
            {
                o.AccountSid = "ACtest";
                o.AuthToken = "token";
                o.From = "+15551234567";
            })
            .UseVonage("vonage", o =>
            {
                o.ApiKey = "key";
                o.ApiSecret = "secret";
                o.From = "MyApp";
            });

        var provider = services.BuildServiceProvider();

        var client = provider.GetRequiredService<ISmsClient>();
        client.Should().NotBeNull();
    }

    [Fact]
    public void AddSmsBridge_CalledTwice_ResolvesWebhookParserResolver()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts => opts.DefaultProvider = "twilio");
        services.AddSmsBridge(opts => opts.DefaultProvider = "twilio");

        using var serviceProvider = services.BuildServiceProvider();
        var resolver = serviceProvider.GetRequiredService<SmsWebhookParserResolver>();

        resolver.Resolve(SmsProviderType.Twilio).Should().BeOfType<TwilioWebhookParser>();
    }

    [Fact]
    public void CustomWebhookParser_RegisteredAfterAddSmsBridge_Wins()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var custom = new CustomTwilioWebhookParser();

        services.AddSmsBridge(opts => opts.DefaultProvider = "twilio");
        services.AddSingleton<ISmsWebhookParser>(custom);

        using var serviceProvider = services.BuildServiceProvider();
        var resolver = serviceProvider.GetRequiredService<SmsWebhookParserResolver>();

        resolver.Resolve(SmsProviderType.Twilio).Should().BeSameAs(custom);
    }

    [Fact]
    public void WebhookParserResolver_UnknownProvider_StillThrows()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts => opts.DefaultProvider = "twilio");

        using var serviceProvider = services.BuildServiceProvider();
        var resolver = serviceProvider.GetRequiredService<SmsWebhookParserResolver>();

        var act = () => resolver.Resolve(SmsProviderType.MessageBird);

        act.Should().Throw<SmsBridgeException>().WithMessage("*No webhook parser is registered*");
    }


    [Fact]
    public void ISmsClient_CanBeResolvedFromDI_WithSmsBoosting()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddSmsBridge(opts =>
            {
                opts.DefaultProvider = "smsboosting";
                opts.Providers["smsboosting"] = new SmsProviderOptions { Type = SmsProviderType.SmsBoosting };
            })
            .UseSmsBoosting("smsboosting", o =>
            {
                o.ApiKey = "key";
                o.From = "MyApp";
            });

        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<ISmsClient>().Should().NotBeNull();
    }

    private sealed class CustomTwilioWebhookParser : ISmsWebhookParser
    {
        public SmsProviderType Provider => SmsProviderType.Twilio;

        public SmsWebhookEvent Parse(IDictionary<string, string> payload) =>
            throw new NotSupportedException();
    }
}
