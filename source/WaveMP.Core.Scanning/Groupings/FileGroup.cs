using WaveMP.Data.Entities;

namespace WaveMP.Core.Scanning.Groupings;

/// <summary>
/// The files of a folder that share a base name (without regard to case), e.g. <c>Song.flac</c>, <c>Song.mkv</c>,
/// <c>song.jpg</c> and <c>Song.lrc</c>. A group with an audio or video file that can be played is a track. A
/// copy-protected audio or video file (see <see cref="MediaFileIssue.Protected"/>) is never one the track plays: it
/// belongs to the track of its other files, and alone it forms no track.
/// </summary>
public sealed class FileGroup(string normalizedBaseName, string baseName, IReadOnlyList<MediaFile> files)
{
    public string NormalizedBaseName { get; } = normalizedBaseName;

    /// <summary>
    /// The base name as written on disk (of the first file of the group by path).
    /// </summary>
    public string BaseName { get; } = baseName;

    public IReadOnlyList<MediaFile> Files { get; } = files;

    /// <summary>
    /// The audio files the track can play: all but the copy-protected ones.
    /// </summary>
    public IEnumerable<MediaFile> Audio => Files.Where(file => file.Kind == MediaFileKind.Audio && !IsProtected(file));

    /// <summary>
    /// The video files the track can play: all but the copy-protected ones.
    /// </summary>
    public IEnumerable<MediaFile> Video => Files.Where(file => file.Kind == MediaFileKind.Video && !IsProtected(file));

    public IEnumerable<MediaFile> Images => Files.Where(file => file.Kind == MediaFileKind.Image);

    public bool IsTrack => Audio.Any() || Video.Any();

    private static bool IsProtected(MediaFile file)
    {
        return file.Issue == MediaFileIssue.Protected;
    }
}
