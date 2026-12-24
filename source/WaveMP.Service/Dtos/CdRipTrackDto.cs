namespace WaveMP.Service.Dtos;

/// <summary>
/// An audio track of a ripped CD.
/// </summary>
public sealed class CdRipTrackDto
{
    /// <summary>
    /// The number of the track on the disc; UploadCdRipTrack takes its WAV file by it.
    /// </summary>
    public required int Number { get; init; }

    /// <summary>
    /// The length of the track in sectors of 1/75 second, from the table of contents.
    /// </summary>
    public required int Sectors { get; init; }

    /// <summary>
    /// The length of the track in milliseconds, from the table of contents.
    /// </summary>
    public required long DurationMs { get; init; }

    /// <summary>
    /// Whether its WAV file is there.
    /// </summary>
    public required bool Uploaded { get; init; }

    /// <summary>
    /// The size of its WAV file in bytes; null until it is uploaded.
    /// </summary>
    public long? WavBytes { get; init; }

    /// <summary>
    /// The title of the CD-Text; null without.
    /// </summary>
    public string? CdTextTitle { get; init; }

    /// <summary>
    /// The performer of the CD-Text; null without.
    /// </summary>
    public string? CdTextPerformer { get; init; }

    /// <summary>
    /// The title written into the FLAC file; null before it is encoded or if none is known.
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// The artist written into the FLAC file; null before it is encoded or if none is known.
    /// </summary>
    public string? Artist { get; init; }

    /// <summary>
    /// The import of the FLAC file (GetImport tells its progress and its song); null before it is handed to the
    /// import pipeline or after the import was removed.
    /// </summary>
    public Guid? ImportId { get; init; }
}
