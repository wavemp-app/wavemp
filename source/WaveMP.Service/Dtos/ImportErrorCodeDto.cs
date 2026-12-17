using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Why a file of the import pipeline was rejected or failed. Clients translate it.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ImportErrorCodeDto>))]
public enum ImportErrorCodeDto
{
    /// <summary>
    /// The library does not use files with this extension, or the file holds neither audio nor video.
    /// </summary>
    [JsonStringEnumMemberName("unsupported_format")]
    UnsupportedFormat,

    /// <summary>
    /// The file cannot be read: it is damaged or no media file.
    /// </summary>
    [JsonStringEnumMemberName("unreadable")]
    Unreadable,

    /// <summary>
    /// The file is protected by a copy protection (DRM) and cannot be played.
    /// </summary>
    [JsonStringEnumMemberName("protected")]
    Protected,

    /// <summary>
    /// A file of the same name is already at the place of the layout template.
    /// </summary>
    [JsonStringEnumMemberName("already_exists")]
    AlreadyExists,

    /// <summary>
    /// The file is larger than an import takes.
    /// </summary>
    [JsonStringEnumMemberName("too_large")]
    TooLarge,

    /// <summary>
    /// Fewer bytes than announced arrived.
    /// </summary>
    [JsonStringEnumMemberName("incomplete")]
    Incomplete,

    /// <summary>
    /// The upload stopped and did not go on in time.
    /// </summary>
    [JsonStringEnumMemberName("upload_expired")]
    UploadExpired,

    /// <summary>
    /// There is no active media source, or its folder is missing.
    /// </summary>
    [JsonStringEnumMemberName("no_media_source")]
    NoMediaSource,

    /// <summary>
    /// The folder of the media source cannot be written (e.g. mounted read-only).
    /// </summary>
    [JsonStringEnumMemberName("media_source_not_writable")]
    MediaSourceNotWritable,

    /// <summary>
    /// The layout template gives no usable place for the file, e.g. the path would be too long.
    /// </summary>
    [JsonStringEnumMemberName("invalid_target")]
    InvalidTarget,

    /// <summary>
    /// The received file or the file in the import folder vanished before it was in the library.
    /// </summary>
    [JsonStringEnumMemberName("file_missing")]
    FileMissing,

    /// <summary>
    /// A song with the same artist and title and a similar duration already has a file of this kind; the import folder
    /// skips such files when its settings say so.
    /// </summary>
    [JsonStringEnumMemberName("duplicate")]
    Duplicate,

    /// <summary>
    /// An unexpected error; the log of the server has the details.
    /// </summary>
    [JsonStringEnumMemberName("unexpected")]
    Unexpected,
}
