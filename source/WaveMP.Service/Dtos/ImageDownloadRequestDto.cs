using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Asks the server to load a picture from an address once, e.g. one dragged from another browser tab, so it can be
/// set as a picture afterwards and is never linked.
/// </summary>
public sealed class ImageDownloadRequestDto
{
    /// <summary>
    /// Longest address in characters.
    /// </summary>
    public const int MaxUrlLength = 2048;

    /// <summary>
    /// The address of the picture: an absolute http or https address on the internet, in the local network only if
    /// the server allows it.
    /// </summary>
    [Required]
    [MaxLength(MaxUrlLength)]
    public required string Url { get; init; }

    /// <summary>
    /// The playlist of the current profile the picture is meant for; the owner of a playlist may load its cover.
    /// Without it, only admins may load pictures (for covers, artist pictures, avatars and own albums).
    /// </summary>
    public Guid? PlaylistId { get; init; }
}
