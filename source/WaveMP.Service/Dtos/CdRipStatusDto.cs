using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Where a ripped CD stands on its way into the library.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<CdRipStatusDto>))]
public enum CdRipStatusDto
{
    /// <summary>
    /// The rip waits for the WAV files of its tracks.
    /// </summary>
    Uploading,

    /// <summary>
    /// All tracks are there; the rip waits for its turn.
    /// </summary>
    Queued,

    /// <summary>
    /// The disc is looked up and its tracks are encoded (see stage).
    /// </summary>
    Processing,

    /// <summary>
    /// The FLAC files are in the import pipeline; the rip waits for their imports to end.
    /// </summary>
    Importing,

    /// <summary>
    /// The imports of all tracks ended; each import tells its own result.
    /// </summary>
    Completed,

    /// <summary>
    /// The rip stopped (see errorCode).
    /// </summary>
    Failed,
}
