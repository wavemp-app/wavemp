using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What happened to the front cover of the release of a ripped CD.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<CdRipCoverStatusDto>))]
public enum CdRipCoverStatusDto
{
    /// <summary>
    /// The front cover is the picture of the album now.
    /// </summary>
    Saved,

    /// <summary>
    /// The album already had a picture; it stays.
    /// </summary>
    AlbumHasCover,

    /// <summary>
    /// The release has no front cover in the Cover Art Archive.
    /// </summary>
    NotFound,

    /// <summary>
    /// Nothing to do: the disc was not found at MusicBrainz, or no track became part of an album.
    /// </summary>
    Skipped,

    /// <summary>
    /// The cover could not be fetched or written.
    /// </summary>
    Failed,
}
