namespace WaveMP.Service.Dtos;

/// <summary>
/// A song (or podcast episode) at Spotify. It is not part of the library of WaveMP.
/// </summary>
public sealed class SpotifyTrackDto
{
    /// <summary>
    /// The Spotify ID.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// The Spotify URI that plays it, e.g. <c>spotify:track:...</c> (SendSpotifyCommand, <c>trackUris</c> and
    /// <c>offsetUri</c>).
    /// </summary>
    public required string Uri { get; init; }

    public required string Name { get; init; }

    /// <summary>
    /// The names of its artists; of an episode the show.
    /// </summary>
    public required IReadOnlyList<string> Artists { get; init; }

    /// <summary>
    /// The name of its album; of an episode the show.
    /// </summary>
    public string? Album { get; init; }

    public required long DurationMilliseconds { get; init; }

    public SpotifyImageDto? Image { get; init; }

    /// <summary>
    /// False if Spotify cannot play it for the account, e.g. in its country.
    /// </summary>
    public required bool IsPlayable { get; init; }

    /// <summary>
    /// The page of the song at Spotify.
    /// </summary>
    public Uri? ExternalUrl { get; init; }
}
