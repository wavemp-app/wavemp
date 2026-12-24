namespace WaveMP.Core.CdRips.Encodings;

/// <summary>
/// Encodes the WAV file of a track to FLAC with ffmpeg (from <c>Transcoding:FfmpegPath</c>, without a shell) and
/// writes its tags. The WAV file stays; the FLAC file is only complete once the encoder returns
/// <see cref="FlacEncodeStatus.Encoded"/>.
/// </summary>
public interface IFlacEncoder
{
    Task<FlacEncodeStatus> EncodeAsync(
        string wavePath,
        string flacPath,
        FlacTags tags,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// The result of an encode.
/// </summary>
public enum FlacEncodeStatus
{
    Encoded,

    /// <summary>
    /// ffmpeg cannot be started; the track can be encoded later.
    /// </summary>
    Unavailable,

    /// <summary>
    /// ffmpeg failed or took too long, or the tags could not be written.
    /// </summary>
    Failed,
}
