using Microsoft.Extensions.Logging;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Protection;
using WaveMP.Core.ServiceKeys.Sources;
using WaveMP.Core.ServiceKeys.States;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.ServiceKeys.Services;

internal sealed class ServiceKeyService(
    ServiceKeyCatalog catalog,
    IServiceKeyRepository repository,
    IServiceKeyProtector protector,
    IServiceKeyEnvironment environment,
    IServiceKeyProvider provider,
    ServiceKeyEnvironmentTestResults environmentTests,
    IEnumerable<IServiceKeyTester> testers,
    TimeProvider timeProvider,
    ILogger<ServiceKeyService> logger) : IServiceKeyService
{
    public async Task<IReadOnlyList<ServiceKeyState>> ListAsync(
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ServiceKey> stored = await repository.ListAsync(userId, cancellationToken);
        return [.. catalog.Of(ScopeOf(userId)).Select(definition =>
            State(definition, stored.FirstOrDefault(key => key.Service == definition.Service)))];
    }

    public async Task<ServiceKeyState?> GetAsync(
        Guid? userId,
        ExternalService service,
        CancellationToken cancellationToken = default)
    {
        if (DefinitionOf(userId, service) is not { } definition)
        {
            return null;
        }

        return State(definition, await repository.FindAsync(userId, service, cancellationToken));
    }

    public async Task<ServiceKeyResult> SaveAsync(
        Guid? userId,
        ExternalService service,
        IReadOnlyDictionary<ServiceKeyField, string?> values,
        CancellationToken cancellationToken = default)
    {
        if (DefinitionOf(userId, service) is not { } definition)
        {
            return ServiceKeyResult.Failed(ServiceKeyOperationStatus.UnknownService);
        }

        if (environment.Read(definition) is not null)
        {
            return ServiceKeyResult.Failed(ServiceKeyOperationStatus.SetByEnvironment);
        }

        ServiceKey? stored = await repository.FindAsync(userId, service, cancellationToken);
        ServiceKeyValues? kept = stored is null ? null : protector.Unprotect(stored.ProtectedValues);
        List<ServiceKeyValidationError> errors = [];
        Dictionary<ServiceKeyField, string> merged = [];
        foreach ((ServiceKeyField field, string? value) in values)
        {
            if (definition.Find(field) is null && !string.IsNullOrWhiteSpace(value))
            {
                errors.Add(new ServiceKeyValidationError(field, ServiceKeyErrorReason.UnknownField));
            }
        }

        foreach (ServiceKeyFieldDefinition field in definition.Fields)
        {
            string? typed = values.GetValueOrDefault(field.Field)?.Trim();
            if (string.IsNullOrEmpty(typed))
            {
                // An empty field keeps the stored value; without one, the field is needed.
                if (kept?[field.Field] is { } previous)
                {
                    merged[field.Field] = previous;
                }
                else
                {
                    errors.Add(new ServiceKeyValidationError(field.Field, ServiceKeyErrorReason.Required));
                }
            }
            else if (typed.Length > field.MaxLength)
            {
                errors.Add(new ServiceKeyValidationError(field.Field, ServiceKeyErrorReason.TooLong, field.MaxLength));
            }
            else if (!field.Pattern.IsMatch(typed))
            {
                errors.Add(new ServiceKeyValidationError(field.Field, ServiceKeyErrorReason.InvalidFormat));
            }
            else
            {
                merged[field.Field] = typed;
            }
        }

        if (errors.Count > 0)
        {
            return ServiceKeyResult.Invalid(errors);
        }

        ServiceKey saved = await repository.SaveAsync(
            userId,
            service,
            protector.Protect(new ServiceKeyValues(merged)),
            timeProvider.GetUtcNow(),
            cancellationToken);
        InvalidateServerKeys(userId, service);
        // Only that the keys changed; the values never go into the log.
        logger.LogInformation("Keys of {Service} saved{Owner}", service, OwnerOf(userId));
        return ServiceKeyResult.Done(State(definition, saved));
    }

    public async Task<ServiceKeyResult> RemoveAsync(
        Guid? userId,
        ExternalService service,
        CancellationToken cancellationToken = default)
    {
        if (DefinitionOf(userId, service) is not { } definition)
        {
            return ServiceKeyResult.Failed(ServiceKeyOperationStatus.UnknownService);
        }

        if (environment.Read(definition) is not null)
        {
            return ServiceKeyResult.Failed(ServiceKeyOperationStatus.SetByEnvironment);
        }

        if (!await repository.DeleteAsync(userId, service, cancellationToken))
        {
            return ServiceKeyResult.Failed(ServiceKeyOperationStatus.NotSet);
        }

        InvalidateServerKeys(userId, service);
        logger.LogInformation("Keys of {Service} removed{Owner}", service, OwnerOf(userId));
        return ServiceKeyResult.Done(State(definition, null));
    }

    public async Task<ServiceKeyResult> TestAsync(
        Guid? userId,
        ExternalService service,
        CancellationToken cancellationToken = default)
    {
        if (DefinitionOf(userId, service) is not { } definition)
        {
            return ServiceKeyResult.Failed(ServiceKeyOperationStatus.UnknownService);
        }

        if (environment.Read(definition) is { } fromEnvironment)
        {
            ServiceKeyTestResult tested = await RunAsync(definition, fromEnvironment, cancellationToken);
            environmentTests.Set(service, tested, timeProvider.GetUtcNow());
            return ServiceKeyResult.Done(State(definition, null));
        }

        ServiceKey? stored = await repository.FindAsync(userId, service, cancellationToken);
        if (stored is null)
        {
            return ServiceKeyResult.Failed(ServiceKeyOperationStatus.NotSet);
        }

        if (protector.Unprotect(stored.ProtectedValues) is not { } values || !values.IsComplete(definition))
        {
            // Nothing to send: the state already says that the keys have to be entered again.
            return ServiceKeyResult.Done(State(definition, stored));
        }

        ServiceKeyTestResult result = await RunAsync(definition, values, cancellationToken);
        await repository.SetTestResultAsync(
            userId,
            service,
            stored.UpdatedAt,
            result,
            timeProvider.GetUtcNow(),
            cancellationToken);
        return ServiceKeyResult.Done(State(definition, await repository.FindAsync(userId, service, cancellationToken)));
    }

    private void InvalidateServerKeys(Guid? userId, ExternalService service)
    {
        // The provider only keeps keys of the server in memory.
        if (userId is null)
        {
            provider.Invalidate(service);
        }
    }

    private static ServiceKeyScope ScopeOf(Guid? userId)
    {
        return userId is null ? ServiceKeyScope.Server : ServiceKeyScope.Profile;
    }

    private static string OwnerOf(Guid? userId)
    {
        return userId is { } id ? $" for profile {id}" : string.Empty;
    }

    private ServiceKeyDefinition? DefinitionOf(Guid? userId, ExternalService service)
    {
        return catalog.Find(service) is { } definition && definition.Scope == ScopeOf(userId) ? definition : null;
    }

    private async Task<ServiceKeyTestResult> RunAsync(
        ServiceKeyDefinition definition,
        ServiceKeyValues values,
        CancellationToken cancellationToken)
    {
        IServiceKeyTester? tester = testers.FirstOrDefault(candidate => candidate.Service == definition.Service);
        if (tester is null)
        {
            logger.LogError("No test is registered for the keys of {Service}", definition.Service);
            return ServiceKeyTestResult.Unavailable;
        }

        try
        {
            ServiceKeyTestResult result = await tester.TestAsync(values, cancellationToken);
            logger.LogInformation("Keys of {Service} tested: {Result}", definition.Service, result);
            return result;
        }
        catch (Exception exception) when (exception is not OperationCanceledException
            || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "The test of the keys of {Service} failed", definition.Service);
            return ServiceKeyTestResult.Unavailable;
        }
    }

    private ServiceKeyState State(ServiceKeyDefinition definition, ServiceKey? stored)
    {
        if (environment.Read(definition) is { } fromEnvironment)
        {
            ServiceKeyEnvironmentTestResults.Tested? tested = environmentTests.Find(definition.Service);
            (ServiceKeyStatus status, ServiceKeyFailure? failure) = StatusOf(tested?.Result);
            return new ServiceKeyState(
                definition,
                ServiceKeySource.Environment,
                fromEnvironment.Fields.ToHashSet(),
                status,
                failure,
                tested?.TestedAt,
                null);
        }

        if (stored is null)
        {
            return new ServiceKeyState(
                definition,
                ServiceKeySource.None,
                new HashSet<ServiceKeyField>(),
                ServiceKeyStatus.NotSet,
                null,
                null,
                null);
        }

        ServiceKeyValues? values = protector.Unprotect(stored.ProtectedValues);
        if (values is null || !values.IsComplete(definition))
        {
            return new ServiceKeyState(
                definition,
                ServiceKeySource.Settings,
                values?.Fields.ToHashSet() ?? [],
                ServiceKeyStatus.Failed,
                ServiceKeyFailure.Unreadable,
                stored.TestedAt,
                stored.UpdatedAt);
        }

        (ServiceKeyStatus storedStatus, ServiceKeyFailure? storedFailure) = StatusOf(stored.TestResult);
        return new ServiceKeyState(
            definition,
            ServiceKeySource.Settings,
            values.Fields.ToHashSet(),
            storedStatus,
            storedFailure,
            stored.TestedAt,
            stored.UpdatedAt);
    }

    private static (ServiceKeyStatus Status, ServiceKeyFailure? Failure) StatusOf(ServiceKeyTestResult? result)
    {
        return result switch
        {
            null => (ServiceKeyStatus.NotTested, null),
            ServiceKeyTestResult.Working => (ServiceKeyStatus.Working, null),
            ServiceKeyTestResult.Rejected => (ServiceKeyStatus.Failed, ServiceKeyFailure.Rejected),
            _ => (ServiceKeyStatus.Failed, ServiceKeyFailure.Unavailable),
        };
    }
}
