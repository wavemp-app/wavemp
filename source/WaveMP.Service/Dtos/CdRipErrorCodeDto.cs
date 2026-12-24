using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Why a ripped CD failed.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<CdRipErrorCodeDto>))]
public enum CdRipErrorCodeDto
{
    /// <summary>
    /// Not all WAV files arrived before the upload timed out (24 hours by default).
    /// </summary>
    UploadExpired,

    /// <summary>
    /// The WAV file of a track is gone, e.g. the data folder was cleared.
    /// </summary>
    TrackMissing,

    /// <summary>
    /// ffmpeg could not encode a track to FLAC.
    /// </summary>
    EncodingFailed,

    /// <summary>
    /// Anything else; the log of the server tells more.
    /// </summary>
    Unexpected,
}
