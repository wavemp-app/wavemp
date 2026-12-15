namespace WaveMP.Core.Scanning.Edits;

/// <summary>
/// A field the metadata editor of several tracks changes.
/// </summary>
public enum TrackMetadataBatchField
{
    Artists,
    Album,
    AlbumArtists,
    Year,

    /// <summary>
    /// The number of each track in the order of the selection.
    /// </summary>
    TrackNumber,

    DiscNumber,
    Genre,
    Mood,

    /// <summary>
    /// The own cover of each track.
    /// </summary>
    Cover,
}
