using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.ServiceKeys.Tests.Fakes;

/// <summary>
/// Keeps the keys in memory with the rules of the database: one entry per owner and service, saving clears the test
/// result, and a test result is only recorded for the values it tested.
/// </summary>
internal sealed class InMemoryServiceKeyRepository : IServiceKeyRepository
{
    private readonly List<ServiceKey> _keys = [];

    public IReadOnlyList<ServiceKey> Stored => _keys;

    /// <summary>
    /// Profiles that exist; saving keys of another profile fails like in the database.
    /// </summary>
    public HashSet<Guid> Users { get; } = [];

    public Task<ServiceKey?> FindAsync(
        Guid? userId,
        ExternalService service,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Copy(_keys.FirstOrDefault(key => key.UserId == userId && key.Service == service)));
    }

    public Task<IReadOnlyList<ServiceKey>> ListAsync(Guid? userId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ServiceKey> keys = [.. _keys.Where(key => key.UserId == userId).Select(key => Copy(key)!)];
        return Task.FromResult(keys);
    }

    public Task<ServiceKey> SaveAsync(
        Guid? userId,
        ExternalService service,
        string protectedValues,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default)
    {
        if (userId is { } id && !Users.Contains(id))
        {
            throw new UserNotFoundException(id);
        }

        _keys.RemoveAll(key => key.UserId == userId && key.Service == service);
        ServiceKey saved = new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Service = service,
            ProtectedValues = protectedValues,
            UpdatedAt = updatedAt,
        };
        _keys.Add(saved);
        return Task.FromResult(Copy(saved)!);
    }

    public Task<bool> DeleteAsync(Guid? userId, ExternalService service, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_keys.RemoveAll(key => key.UserId == userId && key.Service == service) > 0);
    }

    public Task<bool> SetTestResultAsync(
        Guid? userId,
        ExternalService service,
        DateTimeOffset valuesUpdatedAt,
        ServiceKeyTestResult result,
        DateTimeOffset testedAt,
        CancellationToken cancellationToken = default)
    {
        ServiceKey? key = _keys.FirstOrDefault(stored =>
            stored.UserId == userId && stored.Service == service && stored.UpdatedAt == valuesUpdatedAt);
        if (key is null)
        {
            return Task.FromResult(false);
        }

        key.TestResult = result;
        key.TestedAt = testedAt;
        return Task.FromResult(true);
    }

    /// <summary>
    /// Puts a stored entry in place, e.g. one that cannot be decrypted.
    /// </summary>
    public void Add(ServiceKey key)
    {
        _keys.Add(key);
    }

    private static ServiceKey? Copy(ServiceKey? key)
    {
        return key is null
            ? null
            : new ServiceKey
            {
                Id = key.Id,
                UserId = key.UserId,
                Service = key.Service,
                ProtectedValues = key.ProtectedValues,
                UpdatedAt = key.UpdatedAt,
                TestResult = key.TestResult,
                TestedAt = key.TestedAt,
            };
    }
}
