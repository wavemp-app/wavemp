using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Where a preset of the playlist import comes from.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<PlaylistImportPresetKindDto>))]
public enum PlaylistImportPresetKindDto
{
    /// <summary>
    /// Comes with WaveMP, for the export of a known tool.
    /// </summary>
    Shipped,

    /// <summary>
    /// A mapping the profile saved.
    /// </summary>
    Personal,
}
