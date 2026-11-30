using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// The stored keys of external services (<see cref="ServiceKey"/>). An owner is either the server (<c>null</c>) or a
/// profile; every method only reads or changes the rows of the owner it names.
/// </summary>
public interface IServiceKeyRepository
{
    /// <summary>
    /// The keys of the owner for the service, or <c>null</c> if none are stored.
    /// </summary>
    Task<ServiceKey?> FindAsync(Guid? userId, ExternalService service, CancellationToken cancellationToken = default);

    /// <summary>
    /// All keys of the owner.
    /// </summary>
    Task<IReadOnlyList<ServiceKey>> ListAsync(Guid? userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores the encrypted values of the owner for the service and replaces stored ones in one statement, so two
    /// saves at the same time leave one complete row. The result of an earlier test is removed with the old values.
    /// </summary>
    /// <exception cref="UserNotFoundException">The profile does not exist (any more).</exception>
    Task<ServiceKey> SaveAsync(
        Guid? userId,
        ExternalService service,
        string protectedValues,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the keys of the owner for the service. Returns <c>false</c> if none were stored.
    /// </summary>
    Task<bool> DeleteAsync(Guid? userId, ExternalService service, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records the result of a test of the values saved at <paramref name="valuesUpdatedAt"/>. Returns <c>false</c>
    /// and changes nothing if the values were changed or removed in the meantime, so a slow test never marks newer
    /// values.
    /// </summary>
    Task<bool> SetTestResultAsync(
        Guid? userId,
        ExternalService service,
        DateTimeOffset valuesUpdatedAt,
        ServiceKeyTestResult result,
        DateTimeOffset testedAt,
        CancellationToken cancellationToken = default);
}
