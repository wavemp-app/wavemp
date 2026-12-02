using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WaveMP.Data.Entities;
using WaveMP.Data.Texts;

namespace WaveMP.Data.Repositories;

internal sealed class SortKeyUpgradeRepository(WaveMpDbContext dbContext) : ISortKeyUpgradeRepository
{
    /// <summary>
    /// Number of entries written by one statement.
    /// </summary>
    internal const int BatchSize = 5000;

    public Task<bool> IsPendingAsync(CancellationToken cancellationToken = default)
    {
        return dbContext.DataUpgrades.AnyAsync(
            upgrade => upgrade.Name == DataUpgrade.SortKeys && upgrade.CompletedAt == null,
            cancellationToken);
    }

    public Task<int> ApplyAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        IExecutionStrategy strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            async token =>
            {
                await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(token);
                int count = 0;
                count += await UpdateGroupsAsync(
                    await dbContext.Artists.AsNoTracking()
                        .Select(artist => new KeyRow(artist.Id, artist.NormalizedName))
                        .ToListAsync(token),
                    (ids, groups) => $"""
                        UPDATE artists SET sort_group = changed.sort_group
                        FROM unnest({ids}, {groups}) AS changed(id, sort_group)
                        WHERE artists.id = changed.id
                        """,
                    token);
                count += await UpdateGroupsAsync(
                    await dbContext.Albums.AsNoTracking()
                        .Select(album => new KeyRow(album.Id, album.NormalizedTitle))
                        .ToListAsync(token),
                    (ids, groups) => $"""
                        UPDATE albums SET sort_group = changed.sort_group
                        FROM unnest({ids}, {groups}) AS changed(id, sort_group)
                        WHERE albums.id = changed.id
                        """,
                    token);
                count += await UpdateGroupsAsync(
                    await dbContext.Genres.AsNoTracking()
                        .Select(genre => new KeyRow(genre.Id, genre.NormalizedName))
                        .ToListAsync(token),
                    (ids, groups) => $"""
                        UPDATE genres SET sort_group = changed.sort_group
                        FROM unnest({ids}, {groups}) AS changed(id, sort_group)
                        WHERE genres.id = changed.id
                        """,
                    token);
                count += await UpdateGroupsAsync(
                    await dbContext.Moods.AsNoTracking()
                        .Select(mood => new KeyRow(mood.Id, mood.NormalizedName))
                        .ToListAsync(token),
                    (ids, groups) => $"""
                        UPDATE moods SET sort_group = changed.sort_group
                        FROM unnest({ids}, {groups}) AS changed(id, sort_group)
                        WHERE moods.id = changed.id
                        """,
                    token);
                count += await UpdateTracksAsync(
                    await dbContext.Tracks.AsNoTracking()
                        .Select(track => new KeyRow(track.Id, track.Title))
                        .ToListAsync(token),
                    token);
                await dbContext.DataUpgrades
                    .Where(upgrade => upgrade.Name == DataUpgrade.SortKeys)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(upgrade => upgrade.CompletedAt, now), token);
                await transaction.CommitAsync(token);
                return count;
            },
            cancellationToken);
    }

    private async Task<int> UpdateGroupsAsync(
        List<KeyRow> rows,
        Func<Guid[], string[], FormattableString> statement,
        CancellationToken cancellationToken)
    {
        foreach (KeyRow[] batch in rows.Chunk(BatchSize))
        {
            Guid[] ids = [.. batch.Select(row => row.Id)];
            string[] groups = [.. batch.Select(row => SortGroups.Of(row.Text))];
            await dbContext.Database.ExecuteSqlAsync(statement(ids, groups), cancellationToken);
        }

        return rows.Count;
    }

    /// <summary>
    /// The normalized titles of the tracks from their titles, and their sort groups from them.
    /// </summary>
    private async Task<int> UpdateTracksAsync(List<KeyRow> rows, CancellationToken cancellationToken)
    {
        foreach (KeyRow[] batch in rows.Chunk(BatchSize))
        {
            Guid[] ids = [.. batch.Select(row => row.Id)];
            string[] titles = [.. batch.Select(row => NameKeys.Of(row.Text) ?? string.Empty)];
            string[] groups = [.. titles.Select(SortGroups.Of)];
            await dbContext.Database.ExecuteSqlAsync(
                $"""
                UPDATE tracks SET normalized_title = changed.normalized_title, sort_group = changed.sort_group
                FROM unnest({ids}, {titles}, {groups}) AS changed(id, normalized_title, sort_group)
                WHERE tracks.id = changed.id
                """,
                cancellationToken);
        }

        return rows.Count;
    }

    private sealed record KeyRow(Guid Id, string Text);
}
