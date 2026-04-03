using System.Text.Json.Serialization;

namespace SpotifyPlaylistMover.Models;

// ── Token ────────────────────────────────────────────────────────────────────

public sealed record TokenResponse(
    [property: JsonPropertyName("access_token")]  string AccessToken,
    [property: JsonPropertyName("token_type")]    string TokenType,
    [property: JsonPropertyName("expires_in")]    int ExpiresIn,
    [property: JsonPropertyName("refresh_token")] string? RefreshToken,
    [property: JsonPropertyName("scope")]         string? Scope
);

// ── Currently Playing ────────────────────────────────────────────────────────

public sealed record CurrentlyPlayingResponse(
    [property: JsonPropertyName("is_playing")]       bool IsPlaying,
    [property: JsonPropertyName("item")]             TrackObject? Item,
    [property: JsonPropertyName("context")]          ContextObject? Context,
    [property: JsonPropertyName("progress_ms")]      int? ProgressMs,
    [property: JsonPropertyName("currently_playing_type")] string? CurrentlyPlayingType
);

public sealed record ContextObject(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("uri")]  string? Uri,
    [property: JsonPropertyName("href")] string? Href
);

public sealed record TrackObject(
    [property: JsonPropertyName("id")]   string Id,
    [property: JsonPropertyName("uri")]  string Uri,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("artists")] ArtistObject[]? Artists,
    [property: JsonPropertyName("duration_ms")] int DurationMs
);

public sealed record ArtistObject(
    [property: JsonPropertyName("name")] string Name
);

// ── Playlist Tracks ──────────────────────────────────────────────────────────

public sealed record PlaylistTracksResponse(
    [property: JsonPropertyName("items")] PlaylistTrackItem[]? Items,
    [property: JsonPropertyName("next")]  string? Next,
    [property: JsonPropertyName("total")] int Total
);

public sealed record PlaylistTrackItem(
    [property: JsonPropertyName("track")]    TrackObject? Track,
    [property: JsonPropertyName("added_at")] string? AddedAt
);

// ── Playlist Mutation Requests ───────────────────────────────────────────────

public sealed record AddTracksRequest(
    [property: JsonPropertyName("uris")]     string[] Uris,
    [property: JsonPropertyName("position")] int? Position = null
);

public sealed record RemoveTracksRequest(
    [property: JsonPropertyName("tracks")] TrackUri[] Tracks
);

public sealed record TrackUri(
    [property: JsonPropertyName("uri")] string Uri
);

// ── Snapshot ─────────────────────────────────────────────────────────────────

public sealed record SnapshotResponse(
    [property: JsonPropertyName("snapshot_id")] string SnapshotId
);

// ── Error ────────────────────────────────────────────────────────────────────

public sealed record SpotifyErrorWrapper(
    [property: JsonPropertyName("error")] SpotifyError? Error
);

public sealed record SpotifyError(
    [property: JsonPropertyName("status")]  int Status,
    [property: JsonPropertyName("message")] string Message
);
