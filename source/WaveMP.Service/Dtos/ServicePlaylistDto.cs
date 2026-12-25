namespace WaveMP.Service.Dtos;

/// <summary>
/// A playlist of a streaming service that can be imported.
/// </summary>
public sealed class ServicePlaylistDto
{
    /// <summary>
    /// The id of the playlist at the service; <c>liked-songs</c> for the saved songs of Spotify and the liked music of
    /// YouTube.
    /// </summary>
    public required string Id { get; init; }

    public required ServicePlaylistKindDto Kind { get; init; }

    /// <summary>
    /// The name at the service; empty for the saved songs (kind LikedSongs).
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The name of its owner, if the service names one.
    /// </summary>
    public string? Owner { get; init; }

    /// <summary>
    /// The number of its songs, if the service names it.
    /// </summary>
    public int? SongCount { get; init; }

    /// <summary>
    /// The address of its artwork as a thumbnail, if any.
    /// </summary>
    public Uri? ImageUrl { get; init; }

    /// <summary>
    /// Whether its songs can be read: Spotify only lists the songs of the playlists the account owns or collaborates
    /// on.
    /// </summary>
    public required bool CanImport { get; init; }

    /// <summary>
    /// The playlist of the profile an earlier import of this playlist created; another import updates it.
    /// </summary>
    public Guid? ImportedPlaylistId { get; init; }

    /// <summary>
    /// The name of that playlist now.
    /// </summary>
    public string? ImportedPlaylistName { get; init; }
}
