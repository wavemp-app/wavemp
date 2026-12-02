namespace WaveMP.Service.Dtos;

/// <summary>
/// A mood of the tracks (e.g. "Happy" or "Melancholic"), read from the mood tag of their files; moods whose names
/// differ only in case, diacritics, spaces or punctuation are one mood.
/// </summary>
public sealed class MoodDto
{
    public required Guid Id { get; init; }

    /// <summary>
    /// Name of the mood as first found in the tracks; use it as mood filter of the track list.
    /// </summary>
    public required string Name { get; init; }

    public required int TrackCount { get; init; }

    /// <summary>
    /// Albums with tracks of the mood.
    /// </summary>
    public required int AlbumCount { get; init; }

    /// <summary>
    /// The group of the entry in the mood list (ListMoods) (see ListItemGroup), set by the list in the sort orders that
    /// group it; null elsewhere and in the sort orders without groups.
    /// </summary>
    public ListItemGroupDto? Group { get; init; }
}
