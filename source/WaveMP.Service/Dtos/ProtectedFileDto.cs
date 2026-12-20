namespace WaveMP.Service.Dtos;

/// <summary>
/// A copy-protected audio or video file of a media folder (DRM, e.g. a song bought in an old music store), found by
/// the scan. It cannot be played: no song plays it, and a file without another audio or video file of its base name
/// forms no song. WaveMP never removes or gets around the protection.
/// </summary>
public sealed class ProtectedFileDto
{
    /// <summary>
    /// Id of the file.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// The media source the file lies in.
    /// </summary>
    public required Guid SourceId { get; init; }

    /// <summary>
    /// Name of the media source.
    /// </summary>
    public required string SourceName { get; init; }

    /// <summary>
    /// Path relative to the folder of the source with / as separator.
    /// </summary>
    public required string RelativePath { get; init; }

    /// <summary>
    /// Folder of the file relative to the folder of the source; empty for the folder of the source itself.
    /// </summary>
    public required string DirectoryPath { get; init; }

    public required string FileName { get; init; }

    /// <summary>
    /// Audio or Video.
    /// </summary>
    public required MediaFileKindDto Kind { get; init; }

    /// <summary>
    /// Size in bytes.
    /// </summary>
    public required long SizeBytes { get; init; }

    /// <summary>
    /// When the scan found the file for the first time.
    /// </summary>
    public required DateTimeOffset FirstSeenAt { get; init; }

    /// <summary>
    /// The title tag of the file; null without one.
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// The artist tag of the file; null without one.
    /// </summary>
    public string? Artist { get; init; }

    /// <summary>
    /// The song the file belongs to, which plays another audio or video file of the same base name; null if the file
    /// belongs to no song.
    /// </summary>
    public Guid? TrackId { get; init; }

    /// <summary>
    /// Title of that song; null without a song.
    /// </summary>
    public string? TrackTitle { get; init; }
}
