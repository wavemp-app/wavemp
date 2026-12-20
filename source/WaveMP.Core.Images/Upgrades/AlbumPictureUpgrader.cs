using Microsoft.Extensions.Logging;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Settings.Stores;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Images.Upgrades;

/// <summary>
/// Gives every album its one picture file once, on the first start after the update to the fixed names of the
/// pictures, before the first scan (see <see cref="AlbumPictureChoice"/>). The picture is added next to the media files
/// under the fixed name without replacing a file, otherwise kept in the data folder. Earlier pictures stay where they
/// are; the clean-up of the library lists them as unused.
/// </summary>
internal sealed class AlbumPictureUpgrader(
    ICoverRepository covers,
    ICoverSourceReader reader,
    ILibraryCoverService library,
    ISettingsStore store,
    ILogger<AlbumPictureUpgrader> logger)
{
    internal const int BatchSize = 200;

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        PictureUpgradeState state = await store.GetAsync<PictureUpgradeState>(
            PictureUpgradeState.Key,
            cancellationToken);
        if (state.AlbumsDone)
        {
            return;
        }

        int added = 0;
        IReadOnlyList<Guid> albumIds = await covers.ListAlbumIdsWithCoversAsync(cancellationToken);
        foreach (Guid[] batch in albumIds.Chunk(BatchSize))
        {
            IReadOnlyList<CoverCandidateRow> candidates =
                await covers.GetAlbumBatchCandidatesAsync(batch, cancellationToken);
            ILookup<Guid?, CoverCandidateRow> byAlbum =
                candidates.ToLookup(candidate => candidate.AlbumId ?? candidate.TrackAlbumId);
            foreach (Guid albumId in batch)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (AlbumPictureChoice.Choose(albumId, byAlbum[albumId]) is { } chosen
                    && await AddAsync(albumId, chosen, cancellationToken))
                {
                    added++;
                }
            }
        }

        logger.LogInformation(
            "Upgrade to the fixed picture names: {Added} of {Count} albums with pictures got their picture file",
            added,
            albumIds.Count);
        state = await store.GetAsync<PictureUpgradeState>(PictureUpgradeState.Key, CancellationToken.None);
        state.AlbumsDone = true;
        await store.SaveAsync(PictureUpgradeState.Key, state, CancellationToken.None);
    }

    private async Task<bool> AddAsync(Guid albumId, CoverCandidateRow chosen, CancellationToken cancellationToken)
    {
        CoverImage? image = await reader.OpenAsync(chosen, cancellationToken);
        if (image is null)
        {
            logger.LogWarning(
                "The picture {File} of the album {AlbumId} cannot be read; the album keeps the placeholder",
                chosen.RelativePath,
                albumId);
            return false;
        }

        byte[] picture;
        await using (image.Content)
        {
            using MemoryStream copy = new();
            await image.Content.CopyToAsync(copy, cancellationToken);
            picture = copy.ToArray();
        }

        LibraryCoverSaveResult result = await library.AddAsync(
            LibraryCoverOwner.Album(albumId),
            picture,
            CancellationToken.None);
        if (result.Status != LibraryCoverSaveStatus.Saved)
        {
            logger.LogInformation(
                "The album {AlbumId} got no picture file from {File}: {Status}",
                albumId,
                chosen.RelativePath,
                result.Status);
            return false;
        }

        return true;
    }
}
