using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// One page of the imports, the newest first.
/// </summary>
/// <param name="Offset">Number of entries to skip.</param>
/// <param name="Limit">Maximum number of entries.</param>
/// <param name="UserId">Only the imports of this profile; <c>null</c> for all.</param>
/// <param name="Statuses">Only entries with one of these statuses; empty for all.</param>
public sealed record ImportItemListQuery(
    int Offset,
    int Limit,
    Guid? UserId = null,
    IReadOnlyCollection<ImportStatus>? Statuses = null);
