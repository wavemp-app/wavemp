using WaveMP.Data.Entities;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// The playlist of a streaming service an imported playlist was read from.
/// </summary>
/// <param name="Service">The service.</param>
/// <param name="Id">The id of the playlist at the service, e.g. a Spotify ID, or a fixed id for a list without id such
/// as the saved songs.</param>
public sealed record ImportedPlaylistSource(PlaylistSource Service, string Id)
{
    /// <summary>
    /// Longest id of a playlist at a service.
    /// </summary>
    public const int MaxIdLength = 255;

    /// <summary>
    /// Whether the id can be stored: 1 to <see cref="MaxIdLength"/> characters without white space at its ends and
    /// without control characters.
    /// </summary>
    public bool IsValid => Enum.IsDefined(Service)
        && Id.Length is > 0 and <= MaxIdLength
        && Id.Trim().Length == Id.Length
        && !Id.Any(char.IsControl);
}
