using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using SpotifyPlaylistMover;
using SpotifyPlaylistMover.Models;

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

    public static async Task RunAsync(string clientId, string clientSecret)
    {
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
        try { Process.Start(new ProcessStartInfo(authUrl) { UseShellExecute = true }); }
     catch { /* user will use the printed URL */ }

        // Step 2: Listen for the callback
        using var listener = new HttpListener();
        listener.Prefixes.Add(RedirectUri + '/');
        listener.Start();

        Console.WriteLine("Waiting for Spotify redirect...");
        var context = await listener.GetContextAsync();
        var code = context.Request.QueryString["code"];
        var returnedState = context.Request.QueryString["state"];

        // Respond to the browser
        var responseHtml = code is not null
            ? "<html><body><h2>Success! You can close this tab.</h2></body></html>"
            : "<html><body><h2>Authorization failed.</h2></body></html>";
        var buffer = Encoding.UTF8.GetBytes(responseHtml);
        context.Response.ContentLength64 = buffer.Length;
        await context.Response.OutputStream.WriteAsync(buffer);
        context.Response.Close();
        listener.Stop();

        if (code is null || returnedState != state)
        {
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
            new("code", code),
            new("redirect_uri", RedirectUri)
        ]);

        var tokenResponse = await http.SendAsync(tokenRequest);
        var responseBody = await tokenResponse.Content.ReadAsStringAsync();

        if (!tokenResponse.IsSuccessStatusCode)
        {
            Console.Error.WriteLine($"Token exchange failed: {responseBody}");
            return;
        }

        var token = JsonSerializer.Deserialize(responseBody,
            SpotifyJsonContext.Default.TokenResponse);

        Console.WriteLine();
        Console.WriteLine("=== Setup Complete ===");
        Console.WriteLine($"Access Token:  {token?.AccessToken?[..20]}...");
        Console.WriteLine($"Refresh Token: {token?.RefreshToken}");
        Console.WriteLine();
        Console.WriteLine("Copy the Refresh Token into appsettings.json under Spotify:RefreshToken");
    }
}
