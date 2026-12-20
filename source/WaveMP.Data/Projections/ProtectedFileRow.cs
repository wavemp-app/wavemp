using WaveMP.Data.Entities;

namespace WaveMP.Data.Projections;

/// <summary>
/// A copy-protected audio or video file of the library (see <see cref="MediaFileIssue.Protected"/>), which cannot be
/// played.
/// </summary>
/// <param name="MediaFileId">Id of the file.</param>
/// <param name="SourceId">The media source of the file.</param>
/// <param name="SourceName">Name of the media source.</param>
/// <param name="RelativePath">Path relative to the folder of the source with <c>/</c> as separator.</param>
/// <param name="DirectoryPath">Folder of the file relative to the folder of the source; empty for the folder of the
/// source itself.</param>
/// <param name="FileName">Name of the file.</param>
/// <param name="Kind">Audio or video.</param>
/// <param name="Size">Size in bytes.</param>
/// <param name="FirstSeenAt">When the scan found the file for the first time.</param>
/// <param name="Title">The title tag of the file.</param>
/// <param name="Artist">The artist tag of the file.</param>
/// <param name="TrackId">The song the file belongs to, which plays another file of it; <c>null</c> if the file
/// belongs to no song.</param>
/// <param name="TrackTitle">Title of that song.</param>
public sealed record ProtectedFileRow(
    Guid MediaFileId,
    Guid SourceId,
    string SourceName,
    string RelativePath,
    string DirectoryPath,
    string FileName,
    MediaFileKind Kind,
    long Size,
    DateTimeOffset FirstSeenAt,
    string? Title,
    string? Artist,
    Guid? TrackId,
    string? TrackTitle);
