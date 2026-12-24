using WaveMP.Core.CdRips.Metadata;

namespace WaveMP.Core.CdRips.Encodings;

/// <summary>
/// The tags of an encoded track, written as Vorbis comments with the field names MusicBrainz Picard uses.
/// </summary>
/// <param name="Disc">The tags of the disc.</param>
/// <param name="Track">The tags of the track.</param>
/// <param name="TrackNumber">The number of the track on its disc.</param>
/// <param name="TrackCount">The number of tracks of the disc.</param>
/// <param name="DiscId">The disc ID of MusicBrainz (field MUSICBRAINZ_DISCID).</param>
public sealed record FlacTags(
    DiscMetadata Disc,
    DiscTrackMetadata Track,
    int TrackNumber,
    int TrackCount,
    string DiscId);
