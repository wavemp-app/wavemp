using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Jobs.Runs;
using WaveMP.Core.OnlineMetadata.Options;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// Goes through the tracks without genre that were never looked up, then those whose lookup found nothing longer than
/// <see cref="GenreLookupOptions.LookUpAgainAfter"/> ago, oldest first, in batches, and looks up their genres one
/// after another (<see cref="IGenreFinder"/>). A genre found becomes a proposal of the review inbox; while
/// <see cref="OnlineMetadataSettings.ApplyGenresAutomatically"/> is on, a genre of an online service is written into
/// the file at once (never one of another source, see <see cref="GenreProposalSources"/>). If MusicBrainz cannot be
/// reached or limits the requests for longer, the run fails and the next run goes on where it stopped. Switching the
/// lookup off stops the run after the current track.
/// </summary>
internal sealed class GenreLookupRunner(
    IGenreLookupRepository repository,
    IGenreFinder finder,
    IGenreProposalService proposals,
    ISettingsSnapshot<OnlineMetadataSettings> settings,
    IOptions<GenreLookupOptions> options,
    TimeProvider timeProvider,
    ILogger<GenreLookupRunner> logger) : IGenreLookupRunner
{
    /// <summary>
    /// Tracks read from the database at once.
    /// </summary>
    internal const int BatchSize = 50;

    public async Task<GenreLookupJobResult> RunAsync(CancellationToken cancellationToken = default)
    {
        if (!settings.Current.GenreLookupEnabled)
        {
            throw new JobFailedException(
                JobErrorCode.GenreLookupDisabled,
                "The lookup of missing genres is switched off in the settings of the online search.");
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset lookUpAgainBefore = options.Value.LookUpAgainAfter > TimeSpan.Zero
            && options.Value.LookUpAgainAfter < now - DateTimeOffset.MinValue
                ? now - options.Value.LookUpAgainAfter
                : DateTimeOffset.MinValue;
        HashSet<Guid> handled = [];
        Counts counts = new();
        while (true)
        {
            IReadOnlyList<GenreLookupTrackRow> batch = await repository.ListTracksToLookUpAsync(
                BatchSize,
                handled,
                lookUpAgainBefore,
                cancellationToken);
            // A batch of tracks that were all handled already (e.g. while the library changes) ends the run.
            GenreLookupTrackRow[] fresh = [.. batch.Where(track => !handled.Contains(track.TrackId))];
            if (fresh.Length == 0)
            {
                break;
            }

            foreach (GenreLookupTrackRow track in fresh)
            {
                if (!settings.Current.GenreLookupEnabled)
                {
                    logger.LogInformation("The lookup of genres was switched off; the run stops");
                    return counts.ToResult(stopped: true);
                }

                handled.Add(track.TrackId);
                GenreFinding finding = await finder.FindAsync(track, cancellationToken);
                switch (finding.Outcome)
                {
                    case GenreFindingOutcome.Disabled:
                        logger.LogInformation("The lookup of genres was switched off; the run stops");
                        return counts.ToResult(stopped: true);
                    case GenreFindingOutcome.Unavailable:
                        throw new JobFailedException(
                            JobErrorCode.GenreLookupServiceUnavailable,
                            "MusicBrainz cannot be reached or limits the requests"
                            + (finding.RetryAfter is { } wait ? $" for another {wait}." : "."));
                    case GenreFindingOutcome.Incomplete:
                        counts.Incomplete++;
                        continue;
                    default:
                        await SaveAsync(track, finding, counts, cancellationToken);
                        break;
                }
            }
        }

        logger.LogInformation(
            "Genres looked up for {Tracks} tracks: {Proposed} proposed, {Applied} applied, {NotFound} not found, "
            + "{Incomplete} incomplete",
            counts.Checked,
            counts.Proposed,
            counts.Applied,
            counts.NotFound,
            counts.Incomplete);
        return counts.ToResult(stopped: false);
    }

    private async Task SaveAsync(
        GenreLookupTrackRow track,
        GenreFinding finding,
        Counts counts,
        CancellationToken cancellationToken)
    {
        bool found = finding.Outcome == GenreFindingOutcome.Found && finding.Genre is not null;
        bool saved = await repository.SaveAsync(
            new GenreLookup
            {
                TrackId = track.TrackId,
                Status = found ? GenreLookupStatus.Proposed : GenreLookupStatus.NotFound,
                Genre = found ? finding.Genre : null,
                Source = found ? finding.Source : null,
                Identification = finding.Identification,
                RecordingId = finding.RecordingId,
                LookedUpAt = timeProvider.GetUtcNow(),
            },
            cancellationToken);
        if (!saved)
        {
            return;
        }

        if (!found)
        {
            counts.NotFound++;
            return;
        }

        if (settings.Current.ApplyGenresAutomatically
            && finding.Source is { } source
            && GenreProposalSources.AppliesAutomatically(source))
        {
            GenreProposalApplyResult result = await proposals.ApplyAsync([track.TrackId], cancellationToken);
            if (result.AppliedCount > 0)
            {
                counts.Applied++;
                return;
            }
        }

        counts.Proposed++;
    }

    /// <summary>
    /// The numbers of a run.
    /// </summary>
    private sealed class Counts
    {
        public int Proposed { get; set; }

        public int Applied { get; set; }

        public int NotFound { get; set; }

        public int Incomplete { get; set; }

        public int Checked => Proposed + Applied + NotFound + Incomplete;

        public GenreLookupJobResult ToResult(bool stopped)
        {
            return new GenreLookupJobResult(Checked, Proposed, Applied, NotFound, Incomplete, stopped);
        }
    }
}
