using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Why a file of the media folder is in the trash.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<TrashReasonDto>))]
public enum TrashReasonDto
{
    /// <summary>
    /// An admin deleted the file or its song.
    /// </summary>
    Deleted,

    /// <summary>
    /// The file was left over when songs or albums were merged.
    /// </summary>
    Merged,

    /// <summary>
    /// A clean-up of the library removed the file.
    /// </summary>
    CleanedUp,

    /// <summary>
    /// A new file took its place, e.g. a new cover.
    /// </summary>
    Replaced,

    /// <summary>
    /// The file was found in the trash folder without a record of why it is there (e.g. after the database was
    /// restored from an older backup).
    /// </summary>
    Unknown,
}
