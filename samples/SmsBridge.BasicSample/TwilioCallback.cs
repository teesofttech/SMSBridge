using SmsBridge.Abstractions;
using SmsBridge.Webhooks;

internal static class TwilioCallback
{
    internal static void MapTwilioCallback(this WebApplication app)
    {
        var publicUrl = app.Configuration["Twilio:WebhookUrl"];
        if (string.IsNullOrWhiteSpace(publicUrl))
            return;

        var authToken = app.Configuration["SmsBridge:Providers:twilio:AuthToken"]
            ?? throw new InvalidOperationException("The Twilio callback requires the account auth token.");
        var verifier = new TwilioWebhookVerifier(authToken);

        app.MapPost("/webhooks/twilio", async (
            HttpRequest request, SmsWebhookParserResolver resolver, CancellationToken cancellationToken) =>
        {
            if (!request.HasFormContentType)
                return Results.BadRequest();

            var form = await request.ReadFormAsync(cancellationToken);
            var parameters = form.ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
            var headers = request.Headers.ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
            var webhook = new SmsWebhookRequest(
                publicUrl, request.Method, ReadOnlyMemory<byte>.Empty, headers, parameters);

            try
            {
                var parser = resolver.Resolve(SmsProviderType.Twilio);
                var webhookEvent = verifier.VerifyAndParse(webhook, parser);
                // Process the verified event here, for example by updating a delivery record.
                return Results.NoContent();
            }
            catch (SmsWebhookValidationException)
            {
                return Results.Unauthorized();
            }
        });
    }
}
