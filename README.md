# Spotify Playlist Mover

A .NET 10 Worker Service that monitors your Spotify playback and automatically **moves tracks from a source playlist to a target playlist** whenever they start playing.

## How It Works

```
┌─────────────────────────────────────────────────────────────────┐
│                    PlaylistMoverWorker                           │
│                                                                 │
│  PeriodicTimer (every N seconds)                                │
│       │                                                         │
│       ▼                                                         │
│  GET /me/player/currently-playing                               │
│       │                                                         │
│       ├─ Not playing? → skip                                    │
│       ├─ Context ≠ source playlist? → skip                      │
│       ├─ Already moved this session? → skip                     │
│       │                                                         │
│       ▼                                                         │
│  Verify track is still in source playlist                       │
│       │                                                         │
│       ▼                                                         │
│  POST /playlists/{target}/tracks    ← add to target             │
│  DELETE /playlists/{source}/tracks  ← remove from source        │
│       │                                                         │
│       ▼                                                         │
│  Log success, track URI in moved set                            │
└─────────────────────────────────────────────────────────────────┘
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- A **Spotify Premium** account (required for the Web API player endpoints)
- A Spotify Developer App ([create one here](https://developer.spotify.com/dashboard))

## Setup

### 1. Create a Spotify App

1. Go to https://developer.spotify.com/dashboard
2. Create a new app, select **Web API**
3. Set the Redirect URI to `http://localhost:8888/callback`
4. Note your **Client ID** and **Client Secret**

### 2. Configure `appsettings.json`

```json
{
  "Spotify": {
    "ClientId": "your_client_id_here",
    "ClientSecret": "your_client_secret_here",
    "RefreshToken": "",
    "SourcePlaylistId": "37i9dQZF1DXcBWIGoYBM5M",
    "TargetPlaylistId": "your_target_playlist_id",
    "PollingIntervalSeconds": 5
  }
}
```

**Finding Playlist IDs:** Open a playlist in Spotify → Share → Copy link.
The ID is the part after `/playlist/` — e.g., `https://open.spotify.com/playlist/ABC123` → ID is `ABC123`.

### 3. Get Your Refresh Token

Run the setup wizard (requires a browser):

```bash
dotnet run -- --setup
```

This opens Spotify's authorization page. After you approve, the refresh token is printed. Paste it into `appsettings.json`.

### 4. Run

```bash
dotnet run
```

The worker starts polling. Play a song from your source playlist, and it will be moved to the target playlist.

## .NET 10 & C# 14 Features Used

| Feature | Where | Why |
|---|---|---|
| **`field` keyword** (C# 14) | `SpotifyOptions.PollingIntervalSeconds`, `SpotifyAuthService.CurrentRefreshToken` | Field-backed properties with custom validation/logic without manual backing fields |
| **Extension members** (C# 14) | `TrackExtensions.DisplayName` | New `extension(Type)` block syntax for grouping extension members |
| **Collection expressions** | `FormUrlEncodedContent`, `AddTracksRequest`, `RemoveTracksRequest` | `[item1, item2]` syntax for inline collection creation |
| **Primary constructors** | All services and workers | Constructor parameters directly as class fields |
| **Source-generated JSON** | `SpotifyJsonContext` | AOT-compatible, trim-safe JSON serialization |
| **Worker Service hosting** | `Program.cs` | `Host.CreateApplicationBuilder` with `BackgroundService` |
| **`required` members** | `SpotifyOptions` | Compile-time enforcement of required configuration |
| **PeriodicTimer** | `PlaylistMoverWorker` | Efficient, cancellation-aware polling loop |
| **Pattern matching** | `PlaylistMoverWorker.PollAsync` | Nested property patterns for null-safe destructuring |

## Project Structure

```
SpotifyPlaylistMover/
├── Program.cs                    # Entry point, DI setup, --setup flag
├── SpotifyOptions.cs             # Configuration POCO with field keyword
├── SpotifyJsonContext.cs         # Source-generated JSON context
├── SpotifySetup.cs               # One-time OAuth setup wizard
├── Models/
│   └── SpotifyModels.cs          # All Spotify API DTOs as records
├── Extensions/
│   └── TrackExtensions.cs        # C# 14 extension members
├── Services/
│   ├── SpotifyAuthService.cs     # Token refresh management
│   ├── SpotifyApiClient.cs       # Typed HTTP client for Spotify API
│   └── PlaylistMoverWorker.cs    # Background worker (core logic)
├── appsettings.json
└── SpotifyPlaylistMover.csproj
```

## API Scopes Required

| Scope | Purpose |
|---|---|
| `user-read-currently-playing` | Detect the currently playing track |
| `user-read-playback-state` | Read playback context (which playlist) |
| `playlist-read-private` | Verify track membership in source playlist |
| `playlist-read-collaborative` | Support collaborative playlists |
| `playlist-modify-public` | Add/remove tracks from public playlists |
| `playlist-modify-private` | Add/remove tracks from private playlists |

## Notes

- The worker detects the playing track by checking the **playback context URI** matches the source playlist. If you queue a song manually or play it from search, it won't be moved (even if it exists in the source playlist).
- Tracks are deduplicated per session — if a song is still playing across multiple poll ticks, it's only moved once.
- Spotify may rate-limit you at ~180 requests/minute. The default 5-second polling interval is well within limits.
- The refresh token may be rotated by Spotify — the app handles this automatically.
