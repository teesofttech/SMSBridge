namespace SmsBridge.Abstractions;

public enum SmsProviderType
{
    Unknown = 0,
    Twilio = 1,
    Vonage = 2,
    MessageBird = 3,
    AwsSns = 4,
    Infobip = 5,
    Termii = 6,
    Unifonic = 7,
    Sinch = 8,
    Plivo = 9,
    Telnyx = 10,
    SmartSms = 11,
    AfricasTalking = 12,
    Arkesel = 13,
    SevenIo = 14,
    Textmagic = 15,
    Esendex = 16,
    LinkMobility = 17,
    Exotel = 18,
    XCall = 19,
    Jusibe = 20,
    Mesaj = 21,
    Voicebip = 22,
    KudiSms = 23,
    Sendexa = 24,
    EsmsAfrica = 25,
    CelcomAfrica = 26,
    NextSms = 27,
    WinSms = 28,
    Beem = 29,
    Textbelt = 30,
    WigalFrog = 31,
    MNotify = 32,
    Bandwidth = 33,
    ClickSend = 34,
    CmCom = 35,
    // 36-37 are reserved for Kaleyra (#225) and Route Mobile (#227).
    // Preserve stable provider IDs across the independent PRs.
    BulkSms = 38,
    // 39 is reserved for Taqnyat in parallel PR #223; preserve stable provider IDs.
    Cequens = 40
}
