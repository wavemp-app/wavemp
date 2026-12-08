using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Protection;
using WaveMP.Core.ServiceKeys.Sources;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.ServiceKeys.Services;

internal sealed class ServiceKeyProvider(
    ServiceKeyCatalog catalog,
    IServiceKeyEnvironment environment,
    IServiceKeyProtector protector,
    IServiceScopeFactory scopes,
    ILogger<ServiceKeyProvider> logger) : IServiceKeyProvider
{
    private readonly ConcurrentDictionary<ExternalService, Cached> _cache = new();
    private long _version;

    public async Task<ServiceKeyValues?> GetAsync(
        ExternalService service,
        CancellationToken cancellationToken = default)
    {
        if (catalog.Find(service) is not { Scope: ServiceKeyScope.Server } definition)
        {
            return null;
        }

        if (environment.Read(definition) is { } fromEnvironment)
        {
            return fromEnvironment;
        }

        long version = Interlocked.Read(ref _version);
        if (_cache.TryGetValue(service, out Cached? cached) && cached.Version == version)
        {
            return cached.Values;
        }

        ServiceKeyValues? values = await LoadAsync(null, definition, cancellationToken);
        // Only kept if nothing changed while the keys were read, so a change is never covered by older keys.
        if (Interlocked.Read(ref _version) == version)
        {
            _cache[service] = new Cached(values, version);
        }

        return values;
    }

    public async Task<ServiceKeyValues?> GetForProfileAsync(
        Guid userId,
        ExternalService service,
        CancellationToken cancellationToken = default)
    {
        return catalog.Find(service) is { Scope: ServiceKeyScope.Profile } definition
            ? await LoadAsync(userId, definition, cancellationToken)
            : null;
    }

    public void Invalidate(ExternalService service)
    {
        Interlocked.Increment(ref _version);
        _cache.TryRemove(service, out _);
    }

    private async Task<ServiceKeyValues?> LoadAsync(
        Guid? userId,
        ServiceKeyDefinition definition,
        CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        ServiceKey? stored = await scope.ServiceProvider.GetRequiredService<IServiceKeyRepository>()
            .FindAsync(userId, definition.Service, cancellationToken);
        if (stored is null)
        {
            return null;
        }

        ServiceKeyValues? values = protector.Unprotect(stored.ProtectedValues);
        if (values is null)
        {
            logger.LogWarning(
                "The saved keys of {Service} cannot be read; enter them again in the settings of services",
                definition.Service);
            return null;
        }

        return values.IsComplete(definition) ? values : null;
    }

    private sealed record Cached(ServiceKeyValues? Values, long Version);
}
