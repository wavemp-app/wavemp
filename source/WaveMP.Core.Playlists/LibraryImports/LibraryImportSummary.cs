using WaveMP.Core.Playlists.Imports;

namespace WaveMP.Core.Playlists.LibraryImports;

/// <summary>
/// What an import of a library file takes over (preview) or took over (import), as the server counted it.
/// </summary>
/// <param name="Status">Whether the file was read.</param>
/// <param name="SongCount">Number of songs of the file; podcasts, films, TV shows and lectures do not count.</param>
/// <param name="MatchedCount">Number of them the library has.</param>
/// <param name="UnmatchedCount">Number of them the library does not have.</param>
/// <param name="UnmatchedSongs">The first of the songs the library does not have, by artist and title.</param>
/// <param name="RatingCount">Number of songs the library has that are rated in the file.</param>
/// <param name="NewRatingCount">Number of them the profile has not rated yet: they get (got) the rating of the
/// file.</param>
/// <param name="PlayedSongCount">Number of songs the library has that were played in the other player.</param>
/// <param name="PlayCount">Number of their plays the import takes (took) over.</param>
/// <param name="EarlierDateAddedCount">Number of songs whose date added in the file is earlier than that of the
/// library: their date added moves (moved) to it.</param>
/// <param name="MayChangeDatesAdded">Whether the profile may change the dates added (admins).</param>
/// <param name="Playlists">The playlists of the file in their order.</param>
public sealed record LibraryImportSummary(
    LibraryImportStatus Status,
    int SongCount,
    int MatchedCount,
    int UnmatchedCount,
    IReadOnlyList<ImportedSong> UnmatchedSongs,
    int RatingCount,
    int NewRatingCount,
    int PlayedSongCount,
    int PlayCount,
    int EarlierDateAddedCount,
    bool MayChangeDatesAdded,
    IReadOnlyList<LibraryImportPlaylist> Playlists)
{
    public static LibraryImportSummary Of(LibraryImportStatus status)
    {
        return new LibraryImportSummary(status, 0, 0, 0, [], 0, 0, 0, 0, 0, false, []);
    }
}
