using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What the metadata editor of several tracks did with the cover of one track.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<TrackCoverOutcomeDto>))]
public enum TrackCoverOutcomeDto
{
    /// <summary>
    /// The request set no cover, or the track does not exist.
    /// </summary>
    NotSet,

    /// <summary>
    /// The cover was written next to the media files of the track.
    /// </summary>
    MediaFolder,

    /// <summary>
    /// The cover is kept in the data folder of WaveMP, because the folder of the track cannot be written.
    /// </summary>
    DataFolder,

    /// <summary>
    /// The cover could not be set for this track, e.g. because a picture it would replace could not be backed up.
    /// </summary>
    Failed,
}
