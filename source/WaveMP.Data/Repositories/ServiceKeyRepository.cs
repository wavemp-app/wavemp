using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Extensions;

namespace WaveMP.Data.Repositories;

internal sealed class ServiceKeyRepository(WaveMpDbContext dbContext) : IServiceKeyRepository
{
    public Task<ServiceKey?> FindAsync(
        Guid? userId,
        ExternalService service,
        CancellationToken cancellationToken = default)
    {
        return dbContext.ServiceKeys.AsNoTracking()
            .FirstOrDefaultAsync(key => key.UserId == userId && key.Service == service, cancellationToken);
    }

    public async Task<IReadOnlyList<ServiceKey>> ListAsync(
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.ServiceKeys.AsNoTracking()
            .Where(key => key.UserId == userId)
            .OrderBy(key => key.Service)
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceKey> SaveAsync(
        Guid? userId,
        ExternalService service,
        string protectedValues,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default)
    {
        if (userId is { } owner)
        {
            // The lock of the profile keeps a deletion of the profile from running between the check and the write.
            await dbContext.InUserTransactionAsync(
                owner,
                token => UpsertAsync(userId, service, protectedValues, updatedAt, token),
                cancellationToken);
        }
        else
        {
            await UpsertAsync(null, service, protectedValues, updatedAt, cancellationToken);
        }

        return await FindAsync(userId, service, cancellationToken)
            ?? throw new InvalidOperationException("The saved keys of the service cannot be read back.");
    }

    public async Task<bool> DeleteAsync(
        Guid? userId,
        ExternalService service,
        CancellationToken cancellationToken = default)
    {
        int deleted = await dbContext.ServiceKeys
            .Where(key => key.UserId == userId && key.Service == service)
            .ExecuteDeleteAsync(cancellationToken);
        return deleted > 0;
    }

    public async Task<bool> SetTestResultAsync(
        Guid? userId,
        ExternalService service,
        DateTimeOffset valuesUpdatedAt,
        ServiceKeyTestResult result,
        DateTimeOffset testedAt,
        CancellationToken cancellationToken = default)
    {
        int updated = await dbContext.ServiceKeys
            .Where(key => key.UserId == userId && key.Service == service && key.UpdatedAt == valuesUpdatedAt)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(key => key.TestResult, result)
                    .SetProperty(key => key.TestedAt, testedAt),
                cancellationToken);
        return updated > 0;
    }

    private async Task<int> UpsertAsync(
        Guid? userId,
        ExternalService service,
        string protectedValues,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken)
    {
        // The unique index treats nulls as equal, so the conflict also catches the keys of the server.
        return await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO service_keys (id, user_id, service, protected_values, updated_at, test_result, tested_at)
            VALUES ({Guid.CreateVersion7(updatedAt)}, {userId}, {service.ToString()}, {protectedValues},
                {updatedAt}, NULL, NULL)
            ON CONFLICT (user_id, service) DO UPDATE SET
                protected_values = EXCLUDED.protected_values,
                updated_at = EXCLUDED.updated_at,
                test_result = NULL,
                tested_at = NULL
            """,
            cancellationToken);
    }
}
