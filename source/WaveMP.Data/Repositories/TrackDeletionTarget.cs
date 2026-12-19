using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// A song as the admin is about to delete it or single files of it.
/// </summary>
/// <param name="TrackId">Id of the song.</param>
/// <param name="SourceId">Id of the media source its files lie in.</param>
/// <param name="DirectoryPath">Folder of the song relative to the folder of the source.</param>
/// <param name="Files">All files of the song, sorted by path.</param>
/// <param name="Plays">Number of plays of the song in the history of all profiles.</param>
/// <param name="Ratings">Number of profiles that rated the song.</param>
/// <param name="PlaylistEntries">Number of entries of the song in the playlists of all profiles.</param>
/// <param name="Favorites">Number of profiles that marked the song as favorite.</param>
public sealed record TrackDeletionTarget(
    Guid TrackId,
    Guid SourceId,
    string DirectoryPath,
    IReadOnlyList<TrackDeletionFile> Files,
    int Plays,
    int Ratings,
    int PlaylistEntries,
    int Favorites);

/// <summary>
/// A file of a song as the deletion shows it.
/// </summary>
/// <param name="Id">Id of the file.</param>
/// <param name="RelativePath">Path relative to the folder of the source, with <c>/</c>.</param>
/// <param name="Kind">Category of the file.</param>
/// <param name="Size">Size in bytes, as the last scan saw it.</param>
public sealed record TrackDeletionFile(Guid Id, string RelativePath, MediaFileKind Kind, long Size);
