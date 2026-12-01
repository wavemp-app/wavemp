using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Library.Tracks;

/// <summary>
/// A request for a page of the moods of the tracks.
/// </summary>
/// <param name="Offset">Number of moods to skip.</param>
/// <param name="Limit">Maximum number of moods of the page.</param>
/// <param name="Sort">Sort key; by default the name.</param>
/// <param name="Direction">Sort direction; by default descending for the number of tracks.</param>
/// <param name="UserId">The profile to whom <paramref name="MyMusic"/> refers.</param>
/// <param name="MyMusic">Only the tracks of the "my music" of the profile count; ignored without a profile.</param>
/// <param name="SourceId">Only the tracks of this media source count.</param>
public sealed record MoodListRequest(
    int Offset,
    int Limit,
    MoodSortField? Sort = null,
    SortDirection? Direction = null,
    Guid? UserId = null,
    bool MyMusic = false,
    Guid? SourceId = null);
