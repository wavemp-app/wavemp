namespace WaveMP.Data.Projections;

/// <summary>
/// What the groups of a list need of one of its entries: the album, artist, genre and year that may group the entry
/// and the sort group of the text the list is sorted by.
/// </summary>
/// <param name="Id">Id of the entry: the track, album, artist, genre or mood.</param>
/// <param name="AlbumId">Album of the entry: the album of a track, the album itself in the album list; <c>null</c>
/// for tracks without album and in the other lists.</param>
/// <param name="ArtistId">Artist of the entry: the artist of a track, the album artist of an album, the artist itself
/// in the artist list; <c>null</c> if unknown and in the lists of genres and moods.</param>
/// <param name="GenreId">Genre of a track, the genre itself in the genre list; <c>null</c> otherwise.</param>
/// <param name="Year">Year of the track or album; <c>null</c> if unknown and in the other lists.</param>
/// <param name="Letter">Sort group (see <see cref="Texts.SortGroups"/>) of the text the list is sorted by, e.g. the
/// group of the album title when the albums are sorted by title; <see cref="Texts.SortGroups.Other"/> for an entry
/// without that text; <c>null</c> if the list is not sorted by a text.</param>
public sealed record GroupKeyRow(
    Guid Id,
    Guid? AlbumId,
    Guid? ArtistId,
    Guid? GenreId,
    int? Year,
    string? Letter);
