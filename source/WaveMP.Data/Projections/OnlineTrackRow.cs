namespace WaveMP.Data.Projections;

/// <summary>
/// A track as the online search of its metadata needs it: where its files lie and its album.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="SourceId">Id of the media source of the track.</param>
/// <param name="DirectoryPath">Folder of the track relative to the folder of its source.</param>
/// <param name="BaseName">File name of the track without extension, as on disk.</param>
/// <param name="AlbumId">Id of the album, or <c>null</c> for tracks without album.</param>
/// <param name="Duration">Duration of the track, or <c>null</c> if unknown.</param>
public sealed record OnlineTrackRow(
    Guid TrackId,
    Guid SourceId,
    string DirectoryPath,
    string BaseName,
    Guid? AlbumId,
    TimeSpan? Duration);
