using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.States;
using WaveMP.Data.Entities;

namespace WaveMP.Core.ServiceKeys.Services;

/// <summary>
/// The settings of services: the keys of external services, of the server (<c>userId</c> <c>null</c>, for admins) or
/// of one profile (its id). Every method only reads or changes the keys of the owner it names, and only services of
/// that scope (see <see cref="ServiceKeyScope"/>). Stored values are encrypted and never returned; logs only say that
/// keys were set, removed or tested, never the values.
/// </summary>
public interface IServiceKeyService
{
    /// <summary>
    /// The state of every service of the owner, in the order of the catalog.
    /// </summary>
    Task<IReadOnlyList<ServiceKeyState>> ListAsync(Guid? userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The state of the service, or <c>null</c> if the owner has no keys for it.
    /// </summary>
    Task<ServiceKeyState?> GetAsync(
        Guid? userId,
        ExternalService service,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the keys. Surrounding white space is removed; a field that is missing or empty keeps its stored value,
    /// so changing one value does not need the others again. The state is "not tested" afterwards.
    /// </summary>
    /// <exception cref="WaveMP.Data.Repositories.UserNotFoundException">
    /// The profile does not exist (any more).
    /// </exception>
    Task<ServiceKeyResult> SaveAsync(
        Guid? userId,
        ExternalService service,
        IReadOnlyDictionary<ServiceKeyField, string?> values,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the stored keys of the service; the features that need them are off afterwards.
    /// </summary>
    Task<ServiceKeyResult> RemoveAsync(
        Guid? userId,
        ExternalService service,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tests the keys with the service and records the result, which becomes the state. Keys of the environment keep
    /// their result in memory until the next start.
    /// </summary>
    Task<ServiceKeyResult> TestAsync(
        Guid? userId,
        ExternalService service,
        CancellationToken cancellationToken = default);
}
