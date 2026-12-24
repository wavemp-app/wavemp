namespace WaveMP.Core.CdRips.Options;

/// <summary>
/// Fixed limits of the ripped CDs, so the request limits of the host and the API can name them.
/// </summary>
public static class CdRipLimits
{
    /// <summary>
    /// Largest WAV file of one track: 1 GiB, more than a whole CD of 99 minutes needs.
    /// </summary>
    public const long MaxTrackBytes = 1L * 1024 * 1024 * 1024;

    /// <summary>
    /// Room for the header and other chunks of a WAV file next to its audio.
    /// </summary>
    public const long MaxWaveHeaderBytes = 1L * 1024 * 1024;

    /// <summary>
    /// Longest text of the CD-Text (an album title, a performer or a track title) in characters.
    /// </summary>
    public const int MaxTextLength = 512;
}
