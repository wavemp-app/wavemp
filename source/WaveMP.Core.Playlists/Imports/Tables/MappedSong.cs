namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// A row of a table with the values of the fields its mapping gives it.
/// </summary>
/// <param name="Song">The song as the import takes it.</param>
/// <param name="Playlist">The name of its playlist.</param>
/// <param name="AlbumArtist">The album artist.</param>
/// <param name="TrackNumber">The number of the track on its album.</param>
/// <param name="Year">The year.</param>
/// <param name="Isrc">The International Standard Recording Code.</param>
/// <param name="Position">The position in its playlist the row names.</param>
public sealed record MappedSong(
    ImportedSong Song,
    string Playlist,
    string? AlbumArtist = null,
    int? TrackNumber = null,
    int? Year = null,
    string? Isrc = null,
    int? Position = null);
