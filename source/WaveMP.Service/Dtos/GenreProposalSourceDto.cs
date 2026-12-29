using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Where a proposed genre comes from. Further sources may be added later (e.g. an estimate of a language model);
/// clients show an unknown source as a generic one.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<GenreProposalSourceDto>))]
public enum GenreProposalSourceDto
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
