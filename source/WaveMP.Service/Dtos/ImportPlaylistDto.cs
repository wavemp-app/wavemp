using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A playlist to import with its songs in their order.
/// </summary>
public sealed class ImportPlaylistDto
{
    /// <summary>
    /// Name of the new playlist, 1 to 100 characters; for a playlist an earlier import of the same source created, its
    /// new name.
    /// </summary>
    [Required]
    [StringLength(100)]
    public required string Name { get; init; }

    /// <summary>
    /// Its songs, at least one; a song may appear more than once.
    /// </summary>
    [Required]
    [MinLength(1)]
    [MaxLength(10_000)]
    public required IReadOnlyList<ImportSongDto> Songs { get; init; }

    /// <summary>
    /// The playlist of a streaming service it was read from (as the preview names it); another import of it updates
    /// the playlist the first one created: its name, and its songs and their order as the service has them now. Null
    /// for a file.
    /// </summary>
    public PlaylistSourceDto? Source { get; init; }
}
