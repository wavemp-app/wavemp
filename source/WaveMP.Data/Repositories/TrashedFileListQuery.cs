using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// One page of the files in the trash, sorted; equal keys are sorted by the original path and the id.
/// </summary>
public sealed record TrashedFileListQuery(
    int Offset,
    int Limit,
    TrashedFileSortField Sort = TrashedFileSortField.TrashedAt,
    SortDirection Direction = SortDirection.Desc);
