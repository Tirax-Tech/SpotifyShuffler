using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SpotifyPlaylistMover.Models;

namespace SpotifyPlaylistMover.Services;

/// <summary>
/// Manages Spotify OAuth tokens. Uses the refresh_token grant to obtain
/// new access tokens, caching them until near-expiry.
///
/// C# 14: uses <c>field</c> keyword in <see cref="CurrentRefreshToken"/>
/// to allow runtime updates when Spotify rotates the refresh token.
/// </summary>
public sealed class SpotifyAuthService(
    IHttpClientFactory httpClientFactory,
    IOptions<SpotifyOptions> options,
    ILogger<SpotifyAuthService> logger)
{
    const string TokenUrl = "https://accounts.spotify.com/api/token";

    readonly SpotifyOptions _options = options.Value;
    readonly SemaphoreSlim _semaphore = new(1, 1);

    string? _accessToken;
    DateTimeOffset _expiresAt = DateTimeOffset.MinValue;

    /// <summary>
    /// C# 14 field-backed property: holds the most recent refresh token,
    /// which may be rotated by Spotify on each token exchange.
    /// </summary>
    public string CurrentRefreshToken
    {
        get => field ?? _options.RefreshToken;
        private set => field = value;
    }

    /// <summary>
    /// Returns a valid access token, refreshing if needed.
    /// Thread-safe via semaphore — safe for concurrent polling ticks.
    /// </summary>
    public async Task<string> GetAccessTokenAsync(CancellationToken ct = default)
    {
        if (_accessToken is not null && DateTimeOffset.UtcNow < _expiresAt)
            return _accessToken;

        await _semaphore.WaitAsync(ct);
        try
        {
            // Double-check after acquiring the lock
            if (_accessToken is not null && DateTimeOffset.UtcNow < _expiresAt)
                return _accessToken;

            return await RefreshTokenAsync(ct);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    async Task<string> RefreshTokenAsync(CancellationToken ct)
    {
        logger.LogDebug("Refreshing Spotify access token...");

        using var client = httpClientFactory.CreateClient();

        var credentials = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{_options.ClientId}:{_options.ClientSecret}"));

        using var request = new HttpRequestMessage(HttpMethod.Post, TokenUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        request.Content = new FormUrlEncodedContent([
            new("grant_type", "refresh_token"),
            new("refresh_token", CurrentRefreshToken)
        ]);

        using var response = await client.SendAsync(request, ct);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            logger.LogError("Token refresh failed ({Status}): {Body}",
                (int)response.StatusCode, errorBody);
            throw new InvalidOperationException(
                $"Spotify token refresh failed: {response.StatusCode}");
        }

        var token = await JsonSerializer.DeserializeAsync(
            await response.Content.ReadAsStreamAsync(ct),
            SpotifyJsonContext.Default.TokenResponse, ct)
            ?? throw new InvalidOperationException("Null token response from Spotify");

        _accessToken = token.AccessToken;
        _expiresAt = DateTimeOffset.UtcNow.AddSeconds(token.ExpiresIn - 30); // 30s buffer

        // Spotify may rotate refresh tokens
        if (token.RefreshToken is { Length: > 0 } newRefresh)
        {
            CurrentRefreshToken = newRefresh;
            logger.LogInformation("Spotify refresh token was rotated");
        }

        logger.LogInformation("Spotify access token refreshed, expires at {ExpiresAt}", _expiresAt);
        return _accessToken;
    }
}
