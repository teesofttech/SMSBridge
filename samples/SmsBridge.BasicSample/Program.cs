using SmsBridge.Abstractions;
using SmsBridge.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSmsBridge(builder.Configuration.GetSection("SmsBridge"));

var app = builder.Build();

app.MapPost("/send-otp", async (SendOtpRequest request, ISmsClient smsClient, CancellationToken cancellationToken) =>
{
    var result = await smsClient.SendAsync(new SmsMessage
    {
        To = request.PhoneNumber,
        Body = $"Your verification code is {request.Code}"
    }, cancellationToken);

    return result.Success ? Results.Ok(result) : Results.BadRequest(result);
});

app.MapTwilioCallback();
app.Run();

public sealed record SendOtpRequest(string PhoneNumber, string Code);
