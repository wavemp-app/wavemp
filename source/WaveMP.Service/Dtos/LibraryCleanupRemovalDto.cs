using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// How the clean-up removes a file.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<LibraryCleanupRemovalDto>))]
public enum LibraryCleanupRemovalDto
{
    /// <summary>
    /// The file of a media folder goes into the trash of its media folder, where it can be restored.
    /// </summary>
    Trash,

    /// <summary>
    /// The file of the data folder or the empty folder is deleted for good.
    /// </summary>
    Delete,

    /// <summary>
    /// The cache is cleared.
    /// </summary>
    Clear,
}
