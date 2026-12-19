using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// A song as a merge or a split sees it: its place, all its files and the data of the profiles that a merge moves to
/// the song that stays.
/// </summary>
/// <param name="TrackId">Id of the song.</param>
/// <param name="SourceId">Id of the media source its files lie in.</param>
/// <param name="DirectoryPath">Folder of the song relative to the folder of the source.</param>
/// <param name="BaseName">Base name of the song, as on disk.</param>
/// <param name="Title">Title of the song.</param>
/// <param name="ArtistName">Name of its first artist; <c>null</c> if unknown.</param>
/// <param name="Duration">Its duration; <c>null</c> if unknown.</param>
/// <param name="Files">All files of the song, sorted by path.</param>
/// <param name="Plays">Number of plays of the song in the history of all profiles.</param>
/// <param name="Ratings">Number of profiles that rated the song.</param>
/// <param name="PlaylistEntries">Number of entries of the song in the playlists of all profiles.</param>
/// <param name="Favorites">Number of profiles that marked the song as favorite.</param>
public sealed record TrackMergeSong(
    Guid TrackId,
    Guid SourceId,
    string DirectoryPath,
    string BaseName,
    string Title,
    string? ArtistName,
    TimeSpan? Duration,
    IReadOnlyList<TrackMergeFile> Files,
    int Plays,
    int Ratings,
    int PlaylistEntries,
    int Favorites);

/// <summary>
/// A file of a song as a merge or a split sees it.
/// </summary>
/// <param name="Id">Id of the file.</param>
/// <param name="TrackId">Id of the song the file belongs to.</param>
/// <param name="RelativePath">Path relative to the folder of the source, with <c>/</c>.</param>
/// <param name="Extension">Extension in lower case without the dot.</param>
/// <param name="Kind">Category of the file.</param>
/// <param name="Size">Size in bytes, as the last scan saw it.</param>
/// <param name="Bitrate">Bitrate in bit/s; <c>null</c> if unknown.</param>
/// <param name="Duration">Duration of an audio file or video; <c>null</c> if unknown.</param>
/// <param name="Width">Width of a video or picture in pixels; <c>null</c> otherwise.</param>
/// <param name="Height">Height of a video or picture in pixels; <c>null</c> otherwise.</param>
/// <param name="TagCount">How many of the checked tags (title, artist, album, year, track number, genre) the file
/// has.</param>
public sealed record TrackMergeFile(
    Guid Id,
    Guid TrackId,
    string RelativePath,
    string Extension,
    MediaFileKind Kind,
    long Size,
    int? Bitrate,
    TimeSpan? Duration,
    int? Width,
    int? Height,
    int TagCount)
{
    /// <summary>
    /// The folder of the file relative to the folder of the source; empty for the folder of the source itself.
    /// </summary>
    public string DirectoryPath => RelativePath.LastIndexOf('/') is var slash and >= 0
        ? RelativePath[..slash]
        : string.Empty;

    /// <summary>
    /// The name of the file with its extension.
    /// </summary>
    public string FileName => RelativePath[(RelativePath.LastIndexOf('/') + 1)..];
}

/// <summary>
/// A file of the library that gets a new path.
/// </summary>
/// <param name="MediaFileId">The file.</param>
/// <param name="RelativePath">Its new path relative to the folder of its source, with <c>/</c>.</param>
public sealed record TrackFileRename(Guid MediaFileId, string RelativePath);

/// <summary>
/// What a merge writes to the database in one transaction, after its files were moved: the new paths of the moved
/// files, which now belong to the song that stays, the files that went into the trash, the data of the profiles and
/// the other references of the songs that go, which move to the song that stays, and the songs that go.
/// </summary>
/// <param name="TrackId">The song that stays.</param>
/// <param name="MergedTrackIds">The songs that go.</param>
/// <param name="Renames">The files that moved.</param>
/// <param name="TrashedFileIds">The files that went into the trash.</param>
/// <param name="AudioTrackId">The song whose audio file the merged song plays (its corrected song start and end go
/// with it); <c>null</c> without audio file.</param>
/// <param name="VideoTrackId">The song whose video the merged song plays (its corrected song start and end go with
/// it); <c>null</c> without video.</param>
/// <param name="ReplacedFiles">The moves the kept copies of replaced pictures and lyrics of the songs that go
/// follow.</param>
public sealed record TrackMergeChanges(
    Guid TrackId,
    IReadOnlyList<Guid> MergedTrackIds,
    IReadOnlyList<TrackFileRename> Renames,
    IReadOnlyList<Guid> TrashedFileIds,
    Guid? AudioTrackId,
    Guid? VideoTrackId,
    IReadOnlyList<ReplacedFilesMove> ReplacedFiles);

/// <summary>
/// What a split writes to the database in one transaction, after its files were renamed: the new song with the
/// renamed files and the pair of the two songs as "not the same song".
/// </summary>
/// <param name="TrackId">The song that was split; it keeps its data.</param>
/// <param name="NewTrackId">Id of the new song.</param>
/// <param name="BaseName">Base name of the new song, in the folder of the song that was split.</param>
/// <param name="Renames">The renamed files, which belong to the new song.</param>
/// <param name="CreatedAt">When the split happened.</param>
public sealed record TrackSplitChanges(
    Guid TrackId,
    Guid NewTrackId,
    string BaseName,
    IReadOnlyList<TrackFileRename> Renames,
    DateTimeOffset CreatedAt);
