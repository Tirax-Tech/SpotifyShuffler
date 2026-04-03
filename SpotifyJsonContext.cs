using System.Text.Json;
using System.Text.Json.Serialization;
using SpotifyPlaylistMover.Models;

namespace SpotifyPlaylistMover;

/// <summary>
/// Source-generated JSON serialization context — AOT and trim safe.
/// All Spotify DTO types are registered here for compile-time code generation.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = false)]
[JsonSerializable(typeof(TokenResponse))]
[JsonSerializable(typeof(CurrentlyPlayingResponse))]
[JsonSerializable(typeof(PlaylistTracksResponse))]
[JsonSerializable(typeof(AddTracksRequest))]
[JsonSerializable(typeof(RemoveTracksRequest))]
[JsonSerializable(typeof(SnapshotResponse))]
[JsonSerializable(typeof(SpotifyErrorWrapper))]
internal sealed partial class SpotifyJsonContext : JsonSerializerContext;
