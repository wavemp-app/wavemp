namespace WaveMP.Core.Playlists.LibraryImports;

/// <summary>
/// What an import of a library file takes over.
/// </summary>
/// <param name="Playlists">The playlists that the profile does not have under their name yet.</param>
/// <param name="Ratings">The ratings of the songs the profile has not rated yet.</param>
/// <param name="Plays">The play counts, in place of those an earlier import took over.</param>
/// <param name="DatesAdded">The dates added that are earlier than those of the library; only for admins.</param>
public sealed record LibraryImportParts(bool Playlists, bool Ratings, bool Plays, bool DatesAdded)
{
    public static readonly LibraryImportParts All = new(true, true, true, true);
}
