namespace WaveMP.Data.Entities;

/// <summary>
/// Where a proposed genre comes from, in the order the lookup asks the services. Stored as its name, so further
/// sources (e.g. an estimate of a language model) can be added without changing the stored ones.
/// </summary>
public enum GenreProposalSource
{
    /// <summary>
    /// The genres of the recording at MusicBrainz.
    /// </summary>
    MusicBrainzRecording,

    /// <summary>
    /// The genres of the release group (the album) of the recording at MusicBrainz.
    /// </summary>
    MusicBrainzReleaseGroup,

    /// <summary>
    /// The genres of the artist at MusicBrainz.
    /// </summary>
    MusicBrainzArtist,

    /// <summary>
    /// The top tags of the track at Last.fm that are genres of MusicBrainz.
    /// </summary>
    LastFmTrack,

    /// <summary>
    /// The top tags of the artist at Last.fm that are genres of MusicBrainz.
    /// </summary>
    LastFmArtist,

    /// <summary>
    /// The style or genre of the release at Discogs.
    /// </summary>
    Discogs,
}
