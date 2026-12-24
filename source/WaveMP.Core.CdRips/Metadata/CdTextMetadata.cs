using WaveMP.Data.Entities;

namespace WaveMP.Core.CdRips.Metadata;

/// <summary>
/// The tags from the CD-Text of a disc, the fallback when MusicBrainz does not know it. A track without a performer
/// of its own takes the performer of the album. Pure.
/// </summary>
public static class CdTextMetadata
{
    /// <summary>
    /// Whether the disc has any CD-Text.
    /// </summary>
    public static bool HasText(CdRip rip)
    {
        return !string.IsNullOrWhiteSpace(rip.CdTextAlbumTitle)
            || !string.IsNullOrWhiteSpace(rip.CdTextAlbumPerformer)
            || rip.Tracks.Any(track => !string.IsNullOrWhiteSpace(track.CdTextTitle)
                || !string.IsNullOrWhiteSpace(track.CdTextPerformer));
    }

    public static DiscMetadata Of(CdRip rip)
    {
        var albumArtist = DiscCredit.Of(rip.CdTextAlbumPerformer);
        var tracks = rip.Tracks.ToDictionary(
            track => track.Number,
            track => new DiscTrackMetadata(
                track.Number,
                string.IsNullOrWhiteSpace(track.CdTextTitle) ? null : track.CdTextTitle.Trim(),
                DiscCredit.Of(track.CdTextPerformer) ?? albumArtist));
        return new DiscMetadata(
            string.IsNullOrWhiteSpace(rip.CdTextAlbumTitle) ? null : rip.CdTextAlbumTitle.Trim(),
            albumArtist,
            Date: null,
            DiscNumber: null,
            DiscCount: null,
            ReleaseId: null,
            IsCompilation: false,
            tracks);
    }
}
