using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The change made in WaveMP that queued a song for automatic organizing. Clients translate it.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<AutoOrganizeTriggerDto>))]
public enum AutoOrganizeTriggerDto
{
    /// <summary>
    /// The metadata editor wrote the tags of the song (UpdateTrackMetadata, UpdateTrackMetadataBatch).
    /// </summary>
    MetadataEdit,

    /// <summary>
    /// A cover of the song or of its album was uploaded or replaced.
    /// </summary>
    Cover,

    /// <summary>
    /// An own album with the song was applied.
    /// </summary>
    OwnAlbum,

    /// <summary>
    /// The result of the online search was applied to the song or its album.
    /// </summary>
    OnlineMetadata,

    /// <summary>
    /// An admin confirmed the tags of the new song in the review inbox.
    /// </summary>
    Review,
}
