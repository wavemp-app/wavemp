using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Paging, sorting and filter of the mood list.
/// </summary>
/// <param name="Offset">Number of moods to skip.</param>
/// <param name="Limit">Maximum number of moods of the page.</param>
/// <param name="Sort">Sort key; ties are sorted by name.</param>
/// <param name="Direction">Sort direction of the key.</param>
/// <param name="UserId">The user to whom <paramref name="MyMusic"/> refers.</param>
/// <param name="MyMusic">Only the tracks of the "my music" of the user count. Needs <paramref name="UserId"/>.</param>
/// <param name="SourceId">Only the tracks of this media source count.</param>
public sealed record MoodListQuery(
    int Offset,
    int Limit,
    MoodSortField Sort,
    SortDirection Direction,
    Guid? UserId = null,
    bool MyMusic = false,
    Guid? SourceId = null);
