namespace WaveMP.Data.Projections;

/// <summary>
/// A folder with tracks of an album and how many of them it holds.
/// </summary>
/// <param name="SourceId">Id of the media source of the folder.</param>
/// <param name="DirectoryPath">Path of the folder relative to the folder of the source.</param>
/// <param name="TrackCount">Number of tracks of the album in the folder.</param>
public sealed record LibraryImageFolderRow(Guid SourceId, string DirectoryPath, int TrackCount);
