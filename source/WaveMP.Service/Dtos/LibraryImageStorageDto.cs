using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Where a picture of the library is kept.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<LibraryImageStorageDto>))]
public enum LibraryImageStorageDto
{
    /// <summary>
    /// Next to the media files (e.g. Song.jpg, cover.jpg or Title.album.jpg), where every player finds it.
    /// </summary>
    MediaFolder,

    /// <summary>
    /// In the data folder of WaveMP, because the media folder cannot be written or has no unambiguous place for it;
    /// only WaveMP shows it. Clients show a hint to admins.
    /// </summary>
    DataFolder,
}
