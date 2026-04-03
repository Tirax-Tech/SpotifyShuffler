using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using SpotifyPlaylistMover;

/// <summary>
/// One-time setup tool: performs the Spotify Authorization Code flow
/// to obtain a refresh token. Run this once, then paste the token
/// into appsettings.json.
///
/// Usage: dotnet run --project SpotifyPlaylistMover -- --setup
/// </summary>
public static class SpotifySetup
{
    const string AuthorizeUrl = "https://accounts.spotify.com/authorize";
    const string TokenUrl     = "https://accounts.spotify.com/api/token";
    const string RedirectUri  = "http://127.0.0.1:8888/callback";

    static readonly string[] Scopes =
    [
        "user-read-currently-playing",
        "user-read-playback-state",
        "playlist-read-private",
        "playlist-read-collaborative",
        "playlist-modify-public",
        "playlist-modify-private"
    ];

    public static async Task RunAsync(string clientId, string clientSecret,
                                      CancellationToken ct = default) {
        Console.WriteLine("=== Spotify Playlist Mover — Initial Setup ===");
        Console.WriteLine();

        // Step 1: Build authorization URL
        var state = Guid.NewGuid().ToString("N")[..16];
        var scopeString = string.Join(' ', Scopes);
        var authUrl = $"{AuthorizeUrl}?response_type=code"
                    + $"&client_id={Uri.EscapeDataString(clientId)}"
                    + $"&scope={Uri.EscapeDataString(scopeString)}"
                    + $"&redirect_uri={Uri.EscapeDataString(RedirectUri)}"
                    + $"&state={state}";

        Console.WriteLine("Opening browser for Spotify authorization...");
        Console.WriteLine($"If the browser doesn't open, visit:\n{authUrl}");
        Console.WriteLine();

        // Try to open the browser
        try{
            Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true });
        }
        catch{
            /* user will use the printed URL */
        }

        // Step 2: Listen for the callback using Kestrel via minimal APIs
        var callbackTcs = new TaskCompletionSource<(string? Code, string? State)>();

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:8888");
        builder.Logging.ClearProviders();
        var app = builder.Build();

        app.MapGet("/callback", (HttpRequest request) => {
            var code = request.Query["code"].FirstOrDefault();
            var returnedState = request.Query["state"].FirstOrDefault();
            callbackTcs.TrySetResult((code, returnedState));

            return code is not null
                       ? Results.Content("<html><body><h2>Success! You can close this tab.</h2></body></html>", "text/html")
                       : Results.Content("<html><body><h2>Authorization failed.</h2></body></html>", "text/html");
        });

        Console.WriteLine("Waiting for Spotify redirect... (Ctrl+C to cancel)");
        await app.StartAsync(ct);

        await using (ct.Register(() => callbackTcs.TrySetCanceled(ct))){
            var (callbackCode, callbackState) = await callbackTcs.Task;
            await app.StopAsync(ct);
            await app.DisposeAsync();

            if (callbackCode is null || callbackState != state){
                Console.Error.WriteLine("Authorization failed: no code or state mismatch.");
                return;
            }

            // Step 3: Exchange code for tokens
            Console.WriteLine("Exchanging authorization code for tokens...");
            using var http = new HttpClient();

            var credentials = Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));

            using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, TokenUrl);
            tokenRequest.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", credentials);
            tokenRequest.Content = new FormUrlEncodedContent([
                new("grant_type", "authorization_code"),
                new("code", callbackCode),
                new("redirect_uri", RedirectUri)
            ]);

            var tokenResponse = await http.SendAsync(tokenRequest);
            var responseBody = await tokenResponse.Content.ReadAsStringAsync();

            if (!tokenResponse.IsSuccessStatusCode){
                Console.Error.WriteLine($"Token exchange failed: {responseBody}");
                return;
            }

            var token = JsonSerializer.Deserialize(responseBody,
                                                   SpotifyJsonContext.Default.TokenResponse);

            Console.WriteLine();
            Console.WriteLine("=== Setup Complete ===");
            Console.WriteLine($"Access Token:  {token?.AccessToken[..20]}...");
            Console.WriteLine($"Refresh Token: {token?.RefreshToken}");
            Console.WriteLine();
            Console.WriteLine("Copy the Refresh Token into appsettings.json under Spotify:RefreshToken");
        }
    }
}
