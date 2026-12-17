using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Where a file of the import pipeline stands.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ImportStatusDto>))]
public enum ImportStatusDto
{
    /// <summary>
    /// The file is being uploaded; it is not complete yet.
    /// </summary>
    Uploading,

    /// <summary>
    /// The file is complete and waits for the pipeline.
    /// </summary>
    Queued,

    /// <summary>
    /// The pipeline works on the file (see stage).
    /// </summary>
    Processing,

    /// <summary>
    /// The file is in the library (see trackId).
    /// </summary>
    Imported,

    /// <summary>
    /// The file was not taken: not supported, broken, protected or already there (see errorCode). It is deleted.
    /// </summary>
    Rejected,

    /// <summary>
    /// The file could not be imported for a reason outside of the file, e.g. no writable media source (see
    /// errorCode). It is deleted.
    /// </summary>
    Failed,
}
