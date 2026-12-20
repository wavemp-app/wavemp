namespace WaveMP.Core.Scanning.Selections;

/// <summary>
/// The file selection of a track: per category the file it uses, the selection of the admin and the files to choose
/// from.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="Audio">The audio file the track plays.</param>
/// <param name="Video">The video file the track plays.</param>
public sealed record FileSelectionDetails(
    Guid TrackId,
    CategorySelection Audio,
    CategorySelection Video);
