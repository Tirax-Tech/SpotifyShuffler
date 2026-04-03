# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build and Run

```bash
dotnet build              # Build
dotnet run                # Run the worker service
dotnet run -- --setup     # One-time OAuth setup wizard (opens browser)
```

No tests exist in this project. No solution file — use `dotnet` commands directly from the repo root.

## Architecture

This is a .NET 10 Worker Service (C# 14) that polls Spotify's currently-playing endpoint and automatically moves tracks from a source playlist to a target playlist when they start playing.

**Flow:** `PlaylistMoverWorker` uses a `PeriodicTimer` to poll → checks if the playing track's context matches the source playlist → verifies the track is still in source → adds to target → removes from source. Tracks are deduplicated per session via a `HashSet<string>`.

### Key Components

- **`Program.cs`** — Entry point. Routes `--setup` to `SpotifySetup`, otherwise configures DI and starts the hosted worker.
- **`SpotifyAuthService`** — Manages OAuth token lifecycle (refresh grant, caching with expiry buffer, thread-safe via semaphore). Handles Spotify's refresh token rotation.
- **`SpotifyApiClient`** — Typed `HttpClient` wrapping Spotify Web API calls (currently-playing, playlist read/write). All JSON goes through source-generated `SpotifyJsonContext`.
- **`PlaylistMoverWorker`** — `BackgroundService` containing the core poll-and-move loop.
- **`SpotifySetup`** — One-time Authorization Code flow using `HttpListener` on `http://127.0.0.1:8888/callback`.

### Namespaces (all files are in the repo root, no subdirectories)

- `SpotifyPlaylistMover` — Options, setup, JSON context
- `SpotifyPlaylistMover.Models` — Spotify API DTOs (all immutable records)
- `SpotifyPlaylistMover.Services` — Auth, API client, worker
- `SpotifyPlaylistMover.Extensions` — C# 14 extension members on model types

## C# 14 / .NET 10 Specifics

- **`field` keyword** is used in `SpotifyOptions.PollingIntervalSeconds` (clamping) and `SpotifyAuthService.CurrentRefreshToken` (lazy initialization from config).
- **`extension(Type)` blocks** are used in `TrackExtensions.cs` — this is C# 14 syntax, not classic `static` extension methods.
- **Source-generated JSON** via `SpotifyJsonContext` — all new DTOs must be registered with `[JsonSerializable(typeof(...))]` on that class.
- **Collection expressions** (`[item1, item2]`) used throughout for inline collection creation.

## Configuration

`appsettings.json` holds Spotify credentials and playlist IDs under the `"Spotify"` section, bound to `SpotifyOptions`. The `PollingIntervalSeconds` is clamped to 2–60 seconds.