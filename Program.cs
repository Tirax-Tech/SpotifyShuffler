global using Microsoft.Extensions.Logging;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SpotifyPlaylistMover;
using SpotifyPlaylistMover.Services;

// ── One-time setup mode ──────────────────────────────────────────────────────
// Run with: dotnet run -- --setup
if (args is ["--setup"])
{
    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var setupConfig = new ConfigurationBuilder()
        .AddJsonFile("appsettings.json")
        .AddJsonFile($"appsettings.{environment}.json", optional: true)
        .Build();
    var spotifySection = setupConfig.GetSection(SpotifyOptions.SectionName);

    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

    await SpotifySetup.RunAsync(
        spotifySection["ClientId"] ?? throw new InvalidOperationException("ClientId not configured"),
        spotifySection["ClientSecret"] ?? throw new InvalidOperationException("ClientSecret not configured"),
        cts.Token);
    return;
}

var builder = Host.CreateApplicationBuilder(args);

// ── Configuration ────────────────────────────────────────────────────────────
builder.Services.Configure<SpotifyOptions>(
    builder.Configuration.GetSection(SpotifyOptions.SectionName));

// ── HTTP Clients ─────────────────────────────────────────────────────────────
// Named client for token refresh (used by SpotifyAuthService via IHttpClientFactory)
builder.Services.AddHttpClient();

// Typed client for API calls (used by SpotifyApiClient)
builder.Services.AddHttpClient<SpotifyApiClient>(client =>
{
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.Timeout = TimeSpan.FromSeconds(15);
});

// ── Services ─────────────────────────────────────────────────────────────────
builder.Services.AddSingleton<SpotifyAuthService>();
builder.Services.AddHostedService<PlaylistMoverWorker>();

var host = builder.Build();
host.Run();
