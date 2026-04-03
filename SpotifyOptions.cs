namespace SpotifyPlaylistMover;

/// <summary>
/// Configuration for Spotify API integration.
/// Uses C# 14 field-backed property for validation on <see cref="PollingInterval"/>.
/// </summary>
public sealed class SpotifyOptions
{
    public const string SectionName = "Spotify";

    public required string ClientId { get; init; }
    public required string ClientSecret { get; init; }
    public required string RefreshToken { get; init; }
    public required string SourcePlaylistId { get; init; }
    public required string TargetPlaylistId { get; init; }

    /// <summary>
    /// Polling interval in seconds. Uses C# 14 <c>field</c> keyword
    /// to clamp the backing value between 2–60 seconds.
    /// </summary>
    public int PollingIntervalSeconds
    {
        get => field;
        init => field = int.Clamp(value, 2, 60);
    } = 5;

    public TimeSpan PollingInterval => TimeSpan.FromSeconds(PollingIntervalSeconds);

    /// <summary>
    /// Builds the Spotify playlist URI from a playlist ID.
    /// </summary>
    public string SourcePlaylistUri => $"spotify:playlist:{SourcePlaylistId}";
}
