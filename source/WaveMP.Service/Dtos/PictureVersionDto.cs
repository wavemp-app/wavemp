namespace WaveMP.Service.Dtos;

/// <summary>
/// An earlier picture of an album, a song or an artist that an admin replaced in the media folder. WaveMP kept a copy
/// in its data folder, checked byte by byte, before the picture was replaced.
/// </summary>
public sealed class PictureVersionDto
{
    /// <summary>
    /// Id of the earlier picture; its content comes from GetPictureVersionPicture.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// The name the picture had in the media folder, e.g. <c>cover.png</c>.
    /// </summary>
    public required string FileName { get; init; }

    /// <summary>
    /// When the picture was replaced.
    /// </summary>
    public required DateTimeOffset ReplacedAt { get; init; }

    /// <summary>
    /// Size of the picture in bytes.
    /// </summary>
    public required long Size { get; init; }

    /// <summary>
    /// Whether the album, song or artist shows a picture with the same content in the media folder right now, e.g.
    /// after this one was restored.
    /// </summary>
    public required bool IsCurrent { get; init; }
}
