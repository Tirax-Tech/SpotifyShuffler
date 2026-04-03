using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SpotifyPlaylistMover.Extensions;

namespace SpotifyPlaylistMover.Services;

/// <summary>
/// Background worker that polls Spotify's currently-playing endpoint.
/// When a track from the source playlist is detected as playing,
/// it is moved (added to target, removed from source).
///
/// Uses a <see cref="HashSet{T}"/> to track already-moved track URIs
/// during the current session, preventing duplicate move attempts
/// while a song is still playing.
/// </summary>
public sealed class PlaylistMoverWorker(
    SpotifyApiClient spotify,
    IOptions<SpotifyOptions> options,
    ILogger<PlaylistMoverWorker> logger) : BackgroundService
{
    readonly SpotifyOptions _options = options.Value;

    // Tracks we've already moved this session — avoids re-moving on each poll tick
    readonly HashSet<string> _movedTrackUris = [];

    // Last track URI we logged as "now playing" — reduces log noise
    string? _lastLoggedTrackUri;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Playlist mover started. Source: {Source}, Target: {Target}, Poll: {Poll}s",
            _options.SourcePlaylistId, _options.TargetPlaylistId, _options.PollingIntervalSeconds);

        // Use PeriodicTimer (.NET 6+) for efficient, cancellation-aware polling
        using var timer = new PeriodicTimer(_options.PollingInterval);

        // Run immediately on startup, then on each tick
        await PollAsync(stoppingToken);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await PollAsync(stoppingToken);
        }
    }

    async Task PollAsync(CancellationToken ct)
    {
        try
        {
            var playing = await spotify.GetCurrentlyPlayingAsync(ct);

            if (playing is not { IsPlaying: true, Item: { } track, CurrentlyPlayingType: "track" })
            {
                // Nothing playing or it's a podcast/ad
                _lastLoggedTrackUri = null;
                return;
            }

            // Log what's playing (only on track change)
            if (_lastLoggedTrackUri != track.Uri)
            {
                logger.LogInformation("Now playing: {Track}", track.DisplayName);
                _lastLoggedTrackUri = track.Uri;
            }

            // Strategy: Check if the playback context is our source playlist
            // This catches the normal case where the user is playing from the playlist.
            var isFromSourceContext = playing.Context is { Type: "playlist" } ctx
                && ctx.Uri == _options.SourcePlaylistUri;

            if (!isFromSourceContext)
            {
                // Not playing from the source playlist — skip
                return;
            }

            // Skip if we already moved this track in this session
            if (!_movedTrackUris.Add(track.Uri))
            {
                logger.LogDebug("Track {Uri} already moved this session, skipping", track.Uri);
                return;
            }

            // Double-check the track is actually still in the source playlist
            // (it may have been moved on a previous run or by another client)
            var stillInSource = await spotify.IsTrackInPlaylistAsync(
                _options.SourcePlaylistId, track.Uri, ct);

            if (!stillInSource)
            {
                logger.LogInformation(
                    "Track {Track} is no longer in source playlist, skipping move",
                    track.DisplayName);
                return;
            }

            // ── Perform the move: Add to target, then remove from source ─────
            logger.LogInformation("Moving: {Track}", track.DisplayName);

            var addSnapshot = await spotify.AddTrackToPlaylistAsync(
                _options.TargetPlaylistId, track.Uri, ct);
            logger.LogInformation(
                "Added to target playlist (snapshot: {Snapshot})", addSnapshot);

            var removeSnapshot = await spotify.RemoveTrackFromPlaylistAsync(
                _options.SourcePlaylistId, track.Uri, ct);
            logger.LogInformation(
                "Removed from source playlist (snapshot: {Snapshot})", removeSnapshot);

            logger.LogInformation("Successfully moved: {Track}", track.DisplayName);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
        {
            logger.LogWarning("Spotify rate limited — backing off for 10 seconds");
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Spotify API error: {Status}", ex.StatusCode);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Graceful shutdown
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error during poll");
        }
    }
}
