using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WaveMP.Data.Entities;
using WaveMP.Data.Texts;

namespace WaveMP.Data.Repositories;

internal sealed class GenrePlaceholderRepository(WaveMpDbContext dbContext) : IGenrePlaceholderRepository
{
    /// <summary>
    /// Longest name of a genre, as the scan stores it.
    /// </summary>
    private const int GenreMaxLength = 128;

    public Task<GenrePlaceholderChanges> ApplyAsync(
        IReadOnlySet<string> placeholderKeys,
        CancellationToken cancellationToken = default)
    {
        string[] keys = [.. placeholderKeys];
        IExecutionStrategy strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            async token =>
            {
                dbContext.ChangeTracker.Clear();
                await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(token);
                int cleared = await dbContext.Tracks
                    .Where(track => track.Genre != null && keys.Contains(track.Genre.NormalizedName))
                    .ExecuteUpdateAsync(setters => setters.SetProperty(track => track.GenreId, (Guid?)null), token);
                int restored = await RestoreAsync(placeholderKeys, token);
                int removed = await GenreOrphans.DeleteAsync(dbContext, token);
                await transaction.CommitAsync(token);
                return new GenrePlaceholderChanges(cleared, restored, removed);
            },
            cancellationToken);
    }

    /// <summary>
    /// Gives the tracks without genre the genre of their tags where it is no placeholder.
    /// </summary>
    private async Task<int> RestoreAsync(IReadOnlySet<string> placeholderKeys, CancellationToken cancellationToken)
    {
        var tagged = await dbContext.Tracks.AsNoTracking()
            .Where(track => track.GenreId == null)
            .Select(track => new
            {
                track.Id,
                Genre = track.Files
                    .Where(file => file.IsPrimary
                        && ((track.HasAudio && file.Kind == MediaFileKind.Audio)
                            || (!track.HasAudio && file.Kind == MediaFileKind.Video)))
                    .Select(file => file.Tags.Genre)
                    .FirstOrDefault(),
            })
            .Where(row => row.Genre != null)
            .ToListAsync(cancellationToken);

        Dictionary<string, (string Name, List<Guid> Tracks)> byKey = new(StringComparer.Ordinal);
        foreach (var row in tagged)
        {
            string name = Cut(row.Genre!.Trim());
            if (NameKeys.Of(name) is not { } key || placeholderKeys.Contains(key))
            {
                continue;
            }

            if (!byKey.TryGetValue(key, out (string Name, List<Guid> Tracks) entry))
            {
                entry = (name, []);
                byKey[key] = entry;
            }

            entry.Tracks.Add(row.Id);
        }

        if (byKey.Count == 0)
        {
            return 0;
        }

        string[] keys = [.. byKey.Keys];
        Dictionary<string, Guid> genres = await dbContext.Genres.AsNoTracking()
            .Where(genre => keys.Contains(genre.NormalizedName))
            .ToDictionaryAsync(
                genre => genre.NormalizedName,
                genre => genre.Id,
                StringComparer.Ordinal,
                cancellationToken);
        foreach ((string key, (string name, _)) in byKey.Where(entry => !genres.ContainsKey(entry.Key)))
        {
            Genre genre = new() { Id = Guid.CreateVersion7(), Name = name, NormalizedName = key };
            dbContext.Genres.Add(genre);
            genres[key] = genre.Id;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        int restored = 0;
        foreach ((string key, (_, List<Guid> tracks)) in byKey)
        {
            Guid? genreId = genres[key];
            restored += await dbContext.Tracks
                .Where(track => tracks.Contains(track.Id) && track.GenreId == null)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(track => track.GenreId, genreId),
                    cancellationToken);
        }

        return restored;
    }

    private static string Cut(string name)
    {
        return name.Length > GenreMaxLength ? name[..GenreMaxLength].TrimEnd() : name;
    }
}
