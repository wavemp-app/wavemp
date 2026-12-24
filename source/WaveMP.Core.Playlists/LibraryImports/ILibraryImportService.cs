namespace WaveMP.Core.Playlists.LibraryImports;

/// <summary>
/// Imports the library file of the Apple music app or of iTunes (<c>Library.xml</c>, the XML export of the library)
/// for a profile, so its playlists and statistics come along. Every song of the file is found in the library by the
/// path of its file, else by its normalized title and artist and its duration (see
/// <see cref="Metadata.Matches.SongMatcher"/>). The import takes over the playlists of the file (songs without file
/// become wanted songs, as in the import of playlists), the ratings, the play counts and, for admins, the dates added.
/// Files are never changed.
/// </summary>
public interface ILibraryImportService
{
    /// <summary>
    /// Reads the file and tells what an import would take over. Nothing is stored.
    /// </summary>
    Task<LibraryImportSummary> PreviewAsync(
        LibraryImportRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the file again (the library may have changed since a preview) and takes over the chosen parts. Ratings,
    /// plays and dates added are stored in one transaction, then the playlists in another; an import of the same file
    /// again replaces the plays and leaves out the playlists that exist by now, so a failed import can be repeated.
    /// </summary>
    /// <exception cref="Data.Repositories.UserNotFoundException">The profile does not exist.</exception>
    Task<LibraryImportSummary> ImportAsync(
        LibraryImportRequest request,
        LibraryImportParts parts,
        CancellationToken cancellationToken = default);
}
