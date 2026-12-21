using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What an organize operation does.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<OrganizeOperationKindDto>))]
public enum OrganizeOperationKindDto
{
    OwnAlbum,

    Library,

    Undo,

    /// <summary>
    /// Moved songs of the queue of automatic organizing by the layout template after changes made in WaveMP, without a
    /// preview; writes no tags. Can be undone like the other kinds.
    /// </summary>
    Automatic,
}
