namespace WaveMP.Service.Dtos;

/// <summary>
/// What an import of a library file takes over (preview) or took over (import), as the server counted it. The client
/// shows the counts as they are.
/// </summary>
public sealed class LibraryImportDto
{
    /// <summary>
    /// Number of songs of the file; podcasts, films, TV shows and lectures do not count.
    /// </summary>
    public required int SongCount { get; init; }

    /// <summary>
    /// Number of them the library has, found by the path of their file or by title, artist and duration.
    /// </summary>
    public required int MatchedCount { get; init; }

    /// <summary>
    /// Number of them the library does not have.
    /// </summary>
    public required int UnmatchedCount { get; init; }

    /// <summary>
    /// The first of the songs the library does not have (200 by default), by artist and title.
    /// </summary>
    public required IReadOnlyList<LibraryImportSongDto> UnmatchedSongs { get; init; }

    /// <summary>
    /// Number of songs the library has that are rated in the file.
    /// </summary>
    public required int RatingCount { get; init; }

    /// <summary>
    /// Number of them the profile has not rated yet: they get (got) the rating of the file. Existing ratings stay.
    /// </summary>
    public required int NewRatingCount { get; init; }

    /// <summary>
    /// Number of songs the library has that were played in the other player.
    /// </summary>
    public required int PlayedSongCount { get; init; }

    /// <summary>
    /// Number of their plays the import takes (took) over, in place of the plays an earlier import took over.
    /// </summary>
    public required int PlayCount { get; init; }

    /// <summary>
    /// Number of songs whose date added in the file is earlier than that of the library; their date added moves
    /// (moved) to it.
    /// </summary>
    public required int EarlierDateAddedCount { get; init; }

    /// <summary>
    /// Whether the profile may change the dates added, which belong to the library: only admins.
    /// </summary>
    public required bool MayChangeDatesAdded { get; init; }

    /// <summary>
    /// The playlists of the file in their order.
    /// </summary>
    public required IReadOnlyList<LibraryImportPlaylistDto> Playlists { get; init; }
}
