using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The result of the lookup of a ripped CD at MusicBrainz.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<CdRipLookupStatusDto>))]
public enum CdRipLookupStatusDto
{
    /// <summary>
    /// MusicBrainz knows the disc (see releaseId).
    /// </summary>
    Matched,

    /// <summary>
    /// MusicBrainz knows no release with this disc.
    /// </summary>
    NoMatch,

    /// <summary>
    /// Nothing was looked up: the online lookup is switched off.
    /// </summary>
    Skipped,

    /// <summary>
    /// MusicBrainz could not be reached or limited the requests; the songs can be looked up later in the review inbox.
    /// </summary>
    Failed,
}
