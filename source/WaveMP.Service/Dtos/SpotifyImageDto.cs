namespace WaveMP.Service.Dtos;

/// <summary>
/// The artwork of an item at Spotify: HTTPS addresses at Spotify that clients load directly. WaveMP does not store or
/// cache them.
/// </summary>
public sealed class SpotifyImageDto
{
    /// <summary>
    /// The largest picture, for the player.
    /// </summary>
    public required Uri Url { get; init; }

    /// <summary>
    /// A small picture that still fills a list row.
    /// </summary>
    public required Uri ThumbnailUrl { get; init; }
}
