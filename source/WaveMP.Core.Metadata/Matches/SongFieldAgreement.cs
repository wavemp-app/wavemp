namespace WaveMP.Core.Metadata.Matches;

/// <summary>
/// Whether one value of two songs agrees, as <see cref="SongMatcher"/> compares it.
/// </summary>
public enum SongFieldAgreement
{
    /// <summary>
    /// One of the songs does not know the value.
    /// </summary>
    Unknown,

    /// <summary>
    /// Both know the value and it agrees.
    /// </summary>
    Same,

    /// <summary>
    /// Both know the value and it differs.
    /// </summary>
    Different,
}
