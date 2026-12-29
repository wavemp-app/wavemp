namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// Makes the fingerprint of the sound of an audio file for AcoustID.
/// </summary>
public interface IAudioFingerprinter
{
    /// <summary>
    /// The fingerprint of the file, or <c>null</c> if the tool is missing, cannot read the file or takes too long.
    /// Never throws for these.
    /// </summary>
    Task<AudioFingerprint?> CreateAsync(string fullPath, CancellationToken cancellationToken = default);
}
