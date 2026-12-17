namespace WaveMP.Service.Dtos;

/// <summary>
/// The outcome of emptying the trash.
/// </summary>
public sealed class TrashEmptyResultDto
{
    /// <summary>
    /// Files deleted for good.
    /// </summary>
    public required int DeletedCount { get; init; }

    /// <summary>
    /// Files that stay in the trash, because the folder of their media source is not there or they cannot be deleted.
    /// </summary>
    public required int FailedCount { get; init; }
}
