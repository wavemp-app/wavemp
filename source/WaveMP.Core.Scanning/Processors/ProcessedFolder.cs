using WaveMP.Core.Scanning.Groupings;

namespace WaveMP.Core.Scanning.Processors;

/// <summary>
/// The tracks of a folder and the groups of files that belong to no track: album covers and other pictures, and
/// copy-protected audio and video files without a file that can be played (see <see cref="FileGroup.IsTrack"/>).
/// </summary>
public sealed record ProcessedFolder(IReadOnlyList<ProcessedTrack> Tracks, IReadOnlyList<FileGroup> PictureGroups);
