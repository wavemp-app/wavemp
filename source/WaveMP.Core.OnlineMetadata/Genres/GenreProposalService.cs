using Microsoft.Extensions.Logging;
using WaveMP.Core.Metadata.Tags;
using WaveMP.Core.Organizing.Automatic;
using WaveMP.Core.Scanning.Edits;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.OnlineMetadata.Genres;

internal sealed class GenreProposalService(
    IGenreLookupRepository repository,
    ITrackMetadataBatchEditor editor,
    IAutoOrganizeService autoOrganize,
    ILogger<GenreProposalService> logger) : IGenreProposalService
{
    public Task<IReadOnlyDictionary<Guid, GenreProposalRow>> FindAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        return repository.FindProposalsAsync(trackIds, cancellationToken);
    }

    public async Task<GenreProposalApplyResult> ApplyAsync(
        IReadOnlyList<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. trackIds.Distinct()];
        if (ids.Length > IGenreProposalService.MaxTracks)
        {
            throw new ArgumentException(
                $"At most {IGenreProposalService.MaxTracks} proposals can be applied at once.",
                nameof(trackIds));
        }

        IReadOnlyDictionary<Guid, GenreProposalRow> proposals = await repository.FindProposalsAsync(
            ids,
            cancellationToken);
        Dictionary<Guid, GenreProposalApplyItem> items = [];
        foreach (IGrouping<string, GenreProposalRow> group in ids
            .Where(proposals.ContainsKey)
            .Select(id => proposals[id])
            .GroupBy(proposal => proposal.Genre, StringComparer.Ordinal))
        {
            TrackMetadataBatchResult written = await editor.UpdateAsync(
                new TrackMetadataBatchRequest(
                    [.. group.Select(proposal => proposal.TrackId)],
                    new TagChanges { Genre = new TagChange<string?>(group.Key) }),
                cancellationToken);
            foreach (TrackMetadataBatchItem item in written.Items)
            {
                items[item.TrackId] = new GenreProposalApplyItem(item.TrackId, Outcome(item.Outcome), group.Key);
            }
        }

        Guid[] applied = [.. items.Values
            .Where(item => item.Outcome == GenreProposalApplyOutcome.Applied)
            .Select(item => item.TrackId)];
        if (applied.Length > 0)
        {
            // The genre is in the files; the proposals are closed even if the client is gone by now.
            await repository.SetProposalStatusAsync(applied, GenreLookupStatus.Applied, CancellationToken.None);
            logger.LogInformation("Proposed genres applied to {Count} tracks", applied.Length);

            // While automatic organizing is on, the changed tracks follow the layout template.
            await autoOrganize.EnqueueAsync(applied, AutoOrganizeTrigger.MetadataEdit, CancellationToken.None);
        }

        return new GenreProposalApplyResult(
        [
            .. ids.Select(id => items.TryGetValue(id, out GenreProposalApplyItem? item)
                ? item
                : new GenreProposalApplyItem(id, GenreProposalApplyOutcome.NoProposal, null)),
        ]);
    }

    public async Task<bool> DismissAsync(Guid trackId, CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<Guid, GenreProposalRow> proposals =
            await repository.FindProposalsAsync([trackId], cancellationToken);
        return proposals.Count > 0
            && await repository.SetProposalStatusAsync([trackId], GenreLookupStatus.Dismissed, cancellationToken) > 0;
    }

    /// <summary>
    /// A track that has the genre already counts as applied: its file has the proposed genre.
    /// </summary>
    private static GenreProposalApplyOutcome Outcome(TrackMetadataBatchOutcome outcome)
    {
        return outcome switch
        {
            TrackMetadataBatchOutcome.Written or TrackMetadataBatchOutcome.Unchanged =>
                GenreProposalApplyOutcome.Applied,
            TrackMetadataBatchOutcome.NoAudio => GenreProposalApplyOutcome.NoAudio,
            TrackMetadataBatchOutcome.NotWritable => GenreProposalApplyOutcome.NotWritable,
            _ => GenreProposalApplyOutcome.NotFound,
        };
    }
}
