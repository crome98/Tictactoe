using DotNetEnv;
using DotNetEnv.Configuration;
using Tictactoe.Api;
using Tictactoe.Api.Endpoints;
using Tictactoe.Api.Realtime;
using Tictactoe.Application;
using Tictactoe.Application.Bots;
using Tictactoe.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Settings from a git-ignored .env file (AP-2), e.g. Gemini__ApiKey=... becomes Gemini:ApiKey.
// Read as configuration only, never copied into process environment variables.
var envFile = Path.Combine(builder.Environment.ContentRootPath, ".env");
if (File.Exists(envFile))
    builder.Configuration.AddDotNetEnv(envFile, LoadOptions.NoEnvVars());
builder.Configuration.AddEnvironmentVariables();   // added again after .env, so real environment variables win (AP-3)

// Prevent captive dependencies to exist
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
});

var botOptions = builder.Configuration.GetSection(BotOptions.SectionName).Get<BotOptions>() ?? new BotOptions();

builder.Services.AddApplicationServices(botOptions);
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddWebServices();

var app = builder.Build();

app.UseExceptionHandler();
app.UseDefaultFiles();   // "/" -> index.html
app.UseStaticFiles();   // the Angular build in wwwroot (ClientSetup.md CS-4); a no-op when there is none
app.UseRouting();       // after static files: once a route (the fallback below) is chosen, static files would step aside

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.MapGamesEndpoints();
app.MapBotsEndpoints();
app.MapHub<GameHub>(GameHub.Path);
// Any other path is a client route: serve index.html so Angular's router handles it.
// Not /api/** or /hubs/** (CS-5), and not paths that look like files ("main-X.js"): a missing file is a real 404,
// never HTML that a browser would then refuse as a script (CS-4).
app.MapFallbackToFile("{*path:regex(^(?!api(/|$)|hubs(/|$))(?!.*[.][^/]*$).*$)}", "index.html");

app.Run();
