namespace WaveMP.Core.CdRips.Metadata;

/// <summary>
/// The artists of an album or a track as they are written into the tags.
/// </summary>
/// <param name="Text">The text as credited, e.g. "Band &amp; Guest" (field ARTIST or ALBUMARTIST).</param>
/// <param name="Names">The single artists in their order (field ARTISTS or ALBUMARTISTS).</param>
/// <param name="MusicBrainzIds">The MusicBrainz artists in their order; empty without.</param>
public sealed record DiscCredit(string Text, IReadOnlyList<string> Names, IReadOnlyList<Guid> MusicBrainzIds)
{
    /// <summary>
    /// A credit of one artist without a MusicBrainz id, e.g. a performer of the CD-Text; <c>null</c> for an empty
    /// name.
    /// </summary>
    public static DiscCredit? Of(string? name)
    {
        return string.IsNullOrWhiteSpace(name) ? null : new DiscCredit(name.Trim(), [name.Trim()], []);
    }
}

/// <summary>
/// The tags of one track of a disc.
/// </summary>
/// <param name="Number">The number of the track on the disc (from the table of contents).</param>
/// <param name="Title">The title; <c>null</c> if unknown.</param>
/// <param name="Artist">The artists; <c>null</c> if unknown.</param>
/// <param name="RecordingId">The MusicBrainz recording (field MUSICBRAINZ_TRACKID).</param>
/// <param name="ReleaseTrackId">The MusicBrainz track of the release (field MUSICBRAINZ_RELEASETRACKID).</param>
public sealed record DiscTrackMetadata(
    int Number,
    string? Title,
    DiscCredit? Artist,
    Guid? RecordingId = null,
    Guid? ReleaseTrackId = null);

/// <summary>
/// The tags of a disc and its tracks, from MusicBrainz or the CD-Text.
/// </summary>
/// <param name="Album">The album title; <c>null</c> if unknown.</param>
/// <param name="AlbumArtist">The album artists; <c>null</c> if unknown.</param>
/// <param name="Date">The date of the release: <c>YYYY</c>, <c>YYYY-MM</c> or <c>YYYY-MM-DD</c>.</param>
/// <param name="DiscNumber">The number of the disc in its release; <c>null</c> for a release of one disc.</param>
/// <param name="DiscCount">The number of discs of the release; <c>null</c> for a release of one disc.</param>
/// <param name="ReleaseId">The MusicBrainz release (field MUSICBRAINZ_ALBUMID).</param>
/// <param name="IsCompilation">Whether the release is credited to various artists.</param>
/// <param name="Tracks">The tracks by their number on the disc.</param>
public sealed record DiscMetadata(
    string? Album,
    DiscCredit? AlbumArtist,
    string? Date,
    int? DiscNumber,
    int? DiscCount,
    Guid? ReleaseId,
    bool IsCompilation,
    IReadOnlyDictionary<int, DiscTrackMetadata> Tracks)
{
    /// <summary>
    /// Nothing known: the files only get their track numbers.
    /// </summary>
    public static DiscMetadata Empty { get; } = new(
        null,
        null,
        null,
        null,
        null,
        null,
        false,
        new Dictionary<int, DiscTrackMetadata>());

    /// <summary>
    /// The tags of the track with the number, or a track without a title.
    /// </summary>
    public DiscTrackMetadata TrackOf(int number)
    {
        return Tracks.TryGetValue(number, out DiscTrackMetadata? track)
            ? track
            : new DiscTrackMetadata(number, null, null);
    }
}
