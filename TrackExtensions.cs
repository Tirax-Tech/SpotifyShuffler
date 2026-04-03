using SpotifyPlaylistMover.Models;

namespace SpotifyPlaylistMover.Extensions;

/// <summary>
/// C# 14 extension members for Spotify model types.
/// Extension blocks allow grouping related extension methods
/// and properties under a single declaration.
/// </summary>
public static class TrackExtensions
{
    extension(TrackObject track)
    {
        /// <summary>
        /// Returns a human-readable display string like "Artist - Song Name".
        /// </summary>
        public string DisplayName =>
            track.Artists is { Length: > 0 } artists
                ? $"{string.Join(", ", artists.Select(a => a.Name))} — {track.Name}"
                : track.Name;
    }
}
