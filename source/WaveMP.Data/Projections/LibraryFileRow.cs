namespace WaveMP.Data.Projections;

/// <summary>
/// An audio or video file of a track of the library.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="RelativePath">
/// Path of the file relative to the folder of its source, with <c>/</c> as separator.
/// </param>
public sealed record LibraryFileRow(Guid TrackId, string RelativePath);
