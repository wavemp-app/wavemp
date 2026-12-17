namespace WaveMP.Core.Metadata.Probes;

/// <summary>
/// Reads technical information about media files with ffprobe, run as a separate process.
/// </summary>
public interface IMediaProber
{
    /// <summary>
    /// Whether ffprobe can be started.
    /// </summary>
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The technical information, or <c>null</c> if ffprobe cannot read the file or takes too long.
    /// </summary>
    /// <exception cref="ProbeUnavailableException">ffprobe cannot be started.</exception>
    Task<MediaProbeResult?> ProbeAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>
    /// Decodes the first packets of the file and counts the frames that could be decoded, or <c>null</c> if ffprobe
    /// cannot read the file or takes too long. ffprobe alone reports a stream for some damaged files (e.g. random
    /// bytes named <c>.flac</c>) of which not a single frame can be decoded.
    /// </summary>
    /// <exception cref="ProbeUnavailableException">ffprobe cannot be started.</exception>
    Task<DecodedFrames?> DecodeStartAsync(string path, CancellationToken cancellationToken = default);
}
