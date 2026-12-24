using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Where a file of the import pipeline came from.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ImportOriginDto>))]
public enum ImportOriginDto
{
    /// <summary>
    /// Uploaded through the API, e.g. from the web app.
    /// </summary>
    Upload,

    /// <summary>
    /// Taken from the watched import folder (see originPath).
    /// </summary>
    Folder,

    /// <summary>
    /// Encoded from a track of a ripped audio CD (see CreateCdRip).
    /// </summary>
    Cd,
}
