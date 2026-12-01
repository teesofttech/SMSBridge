using Microsoft.Extensions.FileProviders;
using SmsBridge.Playground;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration["AllowedHosts"] ??= "localhost;127.0.0.1;[::1]";
builder.Logging.AddFilter("SmsBridge", LogLevel.None);
builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.None);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 4096);
var sandbox = SandboxGateways.Register(builder.Services, builder.Configuration);

var app = builder.Build();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(Path.Combine(AppContext.BaseDirectory, "wwwroot"))
});

var playground = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "playground.html"));
app.MapGet("/", () => Results.Content($"""
    <!doctype html>
    <html lang="en-GB">
    <head>
      <meta charset="utf-8">
      <meta name="viewport" content="width=device-width, initial-scale=1">
      <meta name="smsbridge-sandbox" content="available">
      <title>SMSBridge gateway playground</title>
      <link rel="stylesheet" href="assets/playground/playground.css">
      <script type="module" src="assets/playground/playground.js"></script>
    </head>
    <body class="playground-local">
      <main>
        <h1>SMSBridge gateway playground</h1>
        {playground}
      </main>
    </body>
    </html>
    """, "text/html"));
app.MapGet("/playground-setup.html", () =>
    Results.Redirect("https://teesofttech.github.io/SMSBridge/playground-setup.html"));
app.MapGet("/api/sandbox", () => Results.Ok(sandbox.Names));
app.MapPost("/api/sandbox/send", sandbox.SendAsync);
app.Run();
