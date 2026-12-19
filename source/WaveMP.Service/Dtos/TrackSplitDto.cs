namespace WaveMP.Service.Dtos;

/// <summary>
/// What splitting a song does (preview) or did. The chosen files get the new base name in the folder of the song and
/// keep their extension; they are renamed, never copied. The song keeps its id, its plays, ratings, favorites,
/// playlist entries and lyrics; the new song starts empty and reads its metadata from its files. The two songs are
/// marked as "not the same song".
/// </summary>
public sealed class TrackSplitDto
{
    /// <summary>
    /// The song that is split.
    /// </summary>
    public required TrackMergeSongDto Track { get; init; }

    /// <summary>
    /// Id of the new song; null in a preview.
    /// </summary>
    public Guid? NewTrackId { get; init; }

    /// <summary>
    /// The base name of the new song.
    /// </summary>
    public required string BaseName { get; init; }

    /// <summary>
    /// The base name WaveMP proposes for the chosen files.
    /// </summary>
    public required string ProposedBaseName { get; init; }

    /// <summary>
    /// All files of the song, sorted by path, with what happens to each.
    /// </summary>
    public required IReadOnlyList<TrackSplitFileDto> Files { get; init; }
}
