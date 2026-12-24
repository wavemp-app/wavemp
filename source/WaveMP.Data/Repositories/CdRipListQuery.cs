namespace WaveMP.Data.Repositories;

/// <summary>
/// One page of the ripped CDs, the newest first.
/// </summary>
/// <param name="Offset">Number of rips to skip.</param>
/// <param name="Limit">Maximum number of rips.</param>
/// <param name="UserId">Only the rips of this profile; <c>null</c> for all.</param>
public sealed record CdRipListQuery(int Offset, int Limit, Guid? UserId = null);
