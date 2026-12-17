using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Whether the import folder takes files.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ImportFolderStateDto>))]
public enum ImportFolderStateDto
{
    /// <summary>
    /// Switched off in the settings of the import folder.
    /// </summary>
    Disabled,

    /// <summary>
    /// The folder does not exist in the container: nothing is mounted at IMPORT_PATH (/import).
    /// </summary>
    Missing,

    /// <summary>
    /// The folder cannot be written, so files can neither be moved out of it nor into _failed.
    /// </summary>
    NotWritable,

    /// <summary>
    /// New files are taken.
    /// </summary>
    Watching,
}
