using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Trash.Services;

/// <summary>
/// One page of the files in the trash.
/// </summary>
/// <param name="Offset">Number of files to skip.</param>
/// <param name="Limit">Maximum number of files of the page.</param>
/// <param name="Sort">Sort key; <see cref="TrashedFileSortField.TrashedAt"/> without it.</param>
/// <param name="Direction">Sort direction; without it the newest first for the time, otherwise ascending.</param>
public sealed record TrashListRequest(
    int Offset,
    int Limit,
    TrashedFileSortField? Sort = null,
    SortDirection? Direction = null);
