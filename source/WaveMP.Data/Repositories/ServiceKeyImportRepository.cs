using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

internal sealed class ServiceKeyImportRepository(WaveMpDbContext dbContext) : IServiceKeyImportRepository
{
    public Task<LegacyServiceKeyImportStatus> ImportAsync(
        LegacyServiceKey legacy,
        Func<string, string> protect,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        IExecutionStrategy strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            async token =>
            {
                dbContext.ChangeTracker.Clear();
                await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(token);

                // Locked until the commit, so a change of the settings at the same time waits for the move.
                ServerSetting? setting = await dbContext.ServerSettings
                    .FromSql($"SELECT * FROM server_settings WHERE key = {legacy.SettingsKey} FOR UPDATE")
                    .SingleOrDefaultAsync(token);
                if (setting is null || Parse(setting.Value) is not { } document)
                {
                    return setting is null
                        ? LegacyServiceKeyImportStatus.NothingToImport
                        : LegacyServiceKeyImportStatus.Unreadable;
                }

                if (!document.TryGetPropertyValue(legacy.Property, out JsonNode? value))
                {
                    return LegacyServiceKeyImportStatus.NothingToImport;
                }

                string? key = value is JsonValue text && text.TryGetValue(out string? found) ? found.Trim() : null;
                LegacyServiceKeyImportStatus status = string.IsNullOrEmpty(key)
                    ? LegacyServiceKeyImportStatus.EmptyRemoved
                    : await StoreAsync(legacy, key, protect, setting.UpdatedAt, token);

                document.Remove(legacy.Property);
                setting.Value = document.ToJsonString();
                setting.UpdatedAt = now;
                await dbContext.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
                dbContext.ChangeTracker.Clear();
                return status;
            },
            cancellationToken);
    }

    private async Task<LegacyServiceKeyImportStatus> StoreAsync(
        LegacyServiceKey legacy,
        string key,
        Func<string, string> protect,
        DateTimeOffset settingsUpdatedAt,
        CancellationToken cancellationToken)
    {
        ServiceKey? existing = await dbContext.ServiceKeys
            .FirstOrDefaultAsync(
                stored => stored.UserId == null && stored.Service == legacy.Service,
                cancellationToken);
        if (existing is null)
        {
            dbContext.ServiceKeys.Add(new ServiceKey
            {
                Id = Guid.CreateVersion7(settingsUpdatedAt),
                UserId = null,
                Service = legacy.Service,
                ProtectedValues = protect(key),
                // The time the key was saved in the settings, so a later comparison sees its real age.
                UpdatedAt = settingsUpdatedAt,
            });
            return LegacyServiceKeyImportStatus.Imported;
        }

        if (existing.UpdatedAt >= settingsUpdatedAt)
        {
            return LegacyServiceKeyImportStatus.KeptNewer;
        }

        existing.ProtectedValues = protect(key);
        existing.UpdatedAt = settingsUpdatedAt;
        existing.TestResult = null;
        existing.TestedAt = null;
        return LegacyServiceKeyImportStatus.ReplacedOlder;
    }

    private static JsonObject? Parse(string json)
    {
        try
        {
            return JsonNode.Parse(json) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
