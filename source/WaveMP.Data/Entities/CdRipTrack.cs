namespace WaveMP.Data.Entities;

/// <summary>
/// An audio track of a ripped CD, from the table of contents, with its WAV file and the import of its FLAC file.
/// </summary>
public class CdRipTrack
{
    public Guid RipId { get; set; }

    /// <summary>
    /// The number of the track on the disc.
    /// </summary>
    public required int Number { get; set; }

    /// <summary>
    /// The start of the track in sectors, with the 150 sectors of the lead-in.
    /// </summary>
    public required int Offset { get; set; }

    /// <summary>
    /// The length of the track in sectors (1/75 second; 2352 bytes of audio each).
    /// </summary>
    public required int Sectors { get; set; }

    /// <summary>
    /// The title of the track in the CD-Text of the disc; <c>null</c> without one.
    /// </summary>
    public string? CdTextTitle { get; set; }

    /// <summary>
    /// The performer of the track in the CD-Text of the disc; <c>null</c> without one.
    /// </summary>
    public string? CdTextPerformer { get; set; }

    /// <summary>
    /// The size of the uploaded WAV file in bytes; <c>null</c> until it is uploaded.
    /// </summary>
    public long? WavBytes { get; set; }

    /// <summary>
    /// The title written into the FLAC file; <c>null</c> before it is encoded or if none is known.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// The artist written into the FLAC file; <c>null</c> before it is encoded or if none is known.
    /// </summary>
    public string? Artist { get; set; }

    /// <summary>
    /// The import of the FLAC file; <c>null</c> before it is handed to the import pipeline or after the import was
    /// removed.
    /// </summary>
    public Guid? ImportId { get; set; }
}
