using WaveMP.Core.CdRips.Discs;
using WaveMP.Data.Entities;

namespace WaveMP.Core.CdRips.Services;

/// <summary>
/// The table of contents and the CD-Text of a disc a desktop app read.
/// </summary>
/// <param name="Toc">The table of contents of the audio session.</param>
/// <param name="AlbumTitle">The album title of the CD-Text.</param>
/// <param name="AlbumPerformer">The performer of the album in the CD-Text.</param>
/// <param name="Tracks">The CD-Text of the tracks; tracks without one may be left out.</param>
public sealed record CreateCdRipCommand(
    DiscToc Toc,
    string? AlbumTitle = null,
    string? AlbumPerformer = null,
    IReadOnlyList<CdTextTrack>? Tracks = null);

/// <summary>
/// The CD-Text of a track.
/// </summary>
/// <param name="Number">The number of the track on the disc.</param>
/// <param name="Title">Its title.</param>
/// <param name="Performer">Its performer.</param>
public sealed record CdTextTrack(int Number, string? Title, string? Performer);

/// <summary>
/// The outcome of the start of a rip.
/// </summary>
public enum CdRipCreateStatus
{
    /// <summary>
    /// The rip exists and waits for the WAV files of its tracks.
    /// </summary>
    Created,

    /// <summary>
    /// The table of contents describes no disc (see <see cref="CdRipCreateResult.TocProblem"/>).
    /// </summary>
    InvalidToc,

    /// <summary>
    /// The CD-Text names a track that is not on the disc, or a track twice.
    /// </summary>
    InvalidCdTextTrack,
}

/// <summary>
/// The outcome of the start of a rip, with the new rip.
/// </summary>
public sealed record CdRipCreateResult(
    CdRipCreateStatus Status,
    CdRip? Rip = null,
    DiscTocProblem? TocProblem = null);

/// <summary>
/// The outcome of the upload of the WAV file of a track.
/// </summary>
public enum CdRipUploadStatus
{
    /// <summary>
    /// The WAV file is kept; once all tracks are there, the rip waits for its turn.
    /// </summary>
    Uploaded,

    /// <summary>
    /// There is no rip with this id that the profile may see.
    /// </summary>
    NotFound,

    /// <summary>
    /// The disc has no track with this number.
    /// </summary>
    TrackNotFound,

    /// <summary>
    /// The rip takes no more WAV files: all are there or it ended.
    /// </summary>
    NotUploading,

    /// <summary>
    /// The file is larger than the track can be.
    /// </summary>
    TooLarge,

    /// <summary>
    /// The file is no WAV file.
    /// </summary>
    NotWave,

    /// <summary>
    /// The WAV file holds no audio of a CD (PCM, two channels, 16 bits, 44.1 kHz).
    /// </summary>
    NotCdAudio,

    /// <summary>
    /// The length of the audio differs from the length of the track in the table of contents by more than the
    /// tolerance.
    /// </summary>
    LengthMismatch,
}

/// <summary>
/// The outcome of the upload of a track, with the rip after it.
/// </summary>
public sealed record CdRipUploadResult(CdRipUploadStatus Status, CdRip? Rip = null);

/// <summary>
/// The outcome of the removal of a rip.
/// </summary>
public enum CdRipRemoveStatus
{
    /// <summary>
    /// The rip and its WAV files are gone; imports of its tracks stay.
    /// </summary>
    Removed,

    /// <summary>
    /// There is no rip with this id that the profile may see.
    /// </summary>
    NotFound,

    /// <summary>
    /// The rip is processed or waits for the imports of its tracks; it can be removed once it ended.
    /// </summary>
    InProgress,
}
