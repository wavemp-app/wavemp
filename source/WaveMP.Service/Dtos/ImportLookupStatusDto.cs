using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The result of the lookup of the metadata of an imported song in the online services.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ImportLookupStatusDto>))]
public enum ImportLookupStatusDto
{
    /// <summary>
    /// The services know the song (see score).
    /// </summary>
    Matched,

    /// <summary>
    /// The services found nothing that fits.
    /// </summary>
    NoMatch,

    /// <summary>
    /// Nothing was looked up: the online lookup is switched off, or the file joined no song.
    /// </summary>
    Skipped,

    /// <summary>
    /// The services could not be reached; the song can be looked up later from the review.
    /// </summary>
    Failed,
}
