namespace WaveMP.Data.Entities;

/// <summary>
/// Where the tags of a ripped CD came from. Stored as its name.
/// </summary>
public enum CdRipMetadataSource
{
    /// <summary>
    /// The release of MusicBrainz that has the disc.
    /// </summary>
    MusicBrainz,

    /// <summary>
    /// The CD-Text of the disc, since MusicBrainz had no match.
    /// </summary>
    CdText,

    /// <summary>
    /// Neither: the files only have their track numbers; the import pipeline names them after the files.
    /// </summary>
    None,
}
