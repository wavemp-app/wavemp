using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// One page of the wanted songs of the admin. Only songs that a playlist still wants are listed.
/// </summary>
/// <param name="State">Which songs: wanted, marked as "will not be added", or with a possible match.</param>
/// <param name="Offset">Number of songs to skip.</param>
/// <param name="Limit">Largest number of songs of the page.</param>
/// <param name="Sort">Sort key.</param>
/// <param name="Direction">Sort direction.</param>
/// <param name="Search">Only songs whose title, artist or album contains the text; <c>null</c> for all.</param>
/// <param name="MatchTrackId">Only songs with a possible match of this track of the library; <c>null</c> for
/// all.</param>
public sealed record WantedTrackListQuery(
    WantedTrackState State,
    int Offset,
    int Limit,
    WantedTrackSortField Sort = WantedTrackSortField.CreatedAt,
    SortDirection Direction = SortDirection.Desc,
    string? Search = null,
    Guid? MatchTrackId = null);
