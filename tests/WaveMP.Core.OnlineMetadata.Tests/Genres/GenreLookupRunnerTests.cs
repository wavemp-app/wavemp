using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Jobs.Runs;
using WaveMP.Core.OnlineMetadata.Genres;
using WaveMP.Core.OnlineMetadata.Options;
using WaveMP.Core.OnlineMetadata.Tests.Fakes;
using WaveMP.Core.Settings.Groups;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.OnlineMetadata.Tests.Genres;

/// <summary>
/// One run of the lookup of missing genres: which tracks it looks up, what it saves and when it applies a genre at
/// once.
/// </summary>
[TestFixture]
public class GenreLookupRunnerTests
{
    private IGenreLookupRepository _repository = null!;
    private IGenreFinder _finder = null!;
    private IGenreProposalService _proposals = null!;
    private FakeSnapshot<OnlineMetadataSettings> _settings = null!;
    private SimulatedClock _clock = null!;
    private GenreLookupRunner _runner = null!;
    private List<GenreLookup> _saved = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<IGenreLookupRepository>();
        _finder = Substitute.For<IGenreFinder>();
        _proposals = Substitute.For<IGenreProposalService>();
        _settings = new FakeSnapshot<OnlineMetadataSettings>(new OnlineMetadataSettings { GenreLookupEnabled = true });
        _clock = new SimulatedClock();
        _saved = [];
        _repository.SaveAsync(Arg.Do<GenreLookup>(_saved.Add), Arg.Any<CancellationToken>()).Returns(true);
        _runner = new GenreLookupRunner(
            _repository,
            _finder,
            _proposals,
            _settings,
            Microsoft.Extensions.Options.Options.Create(new GenreLookupOptions()),
            _clock,
            NullLogger<GenreLookupRunner>.Instance);
    }

    [Test]
    public async Task RunAsync_LookupSwitchedOff_FailsWithItsCode()
    {
        _settings.Current = new OnlineMetadataSettings();

        Func<Task> run = () => _runner.RunAsync();

        (await run.Should().ThrowAsync<JobFailedException>()).Which.Code.Should().Be(JobErrorCode.GenreLookupDisabled);
        await _repository.DidNotReceiveWithAnyArgs().ListTracksToLookUpAsync(default, default!, default, default);
    }

    [Test]
    public async Task RunAsync_GenreFound_SavesAProposal()
    {
        GenreLookupTrackRow track = GivenTracks(1)[0];
        _finder.FindAsync(track, Arg.Any<CancellationToken>()).Returns(Found());

        GenreLookupJobResult result = await _runner.RunAsync();

        result.Should().Be(new GenreLookupJobResult(1, 1, 0, 0, 0, false));
        GenreLookup saved = _saved.Single();
        saved.TrackId.Should().Be(track.TrackId);
        saved.Status.Should().Be(GenreLookupStatus.Proposed);
        saved.Genre.Should().Be("Grunge");
        saved.Source.Should().Be(GenreProposalSource.MusicBrainzRecording);
        saved.LookedUpAt.Should().Be(_clock.GetUtcNow());
        await _proposals.DidNotReceiveWithAnyArgs().ApplyAsync(default!, default);
    }

    [Test]
    public async Task RunAsync_ApplyAutomatically_WritesTheGenreAtOnce()
    {
        _settings.Current = new OnlineMetadataSettings { GenreLookupEnabled = true, ApplyGenresAutomatically = true };
        GenreLookupTrackRow track = GivenTracks(1)[0];
        _finder.FindAsync(track, Arg.Any<CancellationToken>()).Returns(Found());
        _proposals.ApplyAsync(Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>()).Returns(
            new GenreProposalApplyResult(
                [new GenreProposalApplyItem(track.TrackId, GenreProposalApplyOutcome.Applied, "Grunge")]));

        GenreLookupJobResult result = await _runner.RunAsync();

        result.Applied.Should().Be(1);
        result.Proposed.Should().Be(0);
        await _proposals.Received(1).ApplyAsync(
            Arg.Is<IReadOnlyList<Guid>>(ids => ids.SequenceEqual(new[] { track.TrackId })),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RunAsync_ApplyAutomaticallyFileNotWritable_KeepsTheProposal()
    {
        _settings.Current = new OnlineMetadataSettings { GenreLookupEnabled = true, ApplyGenresAutomatically = true };
        GenreLookupTrackRow track = GivenTracks(1)[0];
        _finder.FindAsync(track, Arg.Any<CancellationToken>()).Returns(Found());
        _proposals.ApplyAsync(Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>()).Returns(
            new GenreProposalApplyResult(
                [new GenreProposalApplyItem(track.TrackId, GenreProposalApplyOutcome.NotWritable, "Grunge")]));

        GenreLookupJobResult result = await _runner.RunAsync();

        result.Proposed.Should().Be(1);
        result.Applied.Should().Be(0);
    }

    [Test]
    public async Task RunAsync_ApplyAutomaticallyOtherSource_WaitsForTheAdmin()
    {
        _settings.Current = new OnlineMetadataSettings { GenreLookupEnabled = true, ApplyGenresAutomatically = true };
        GenreLookupTrackRow track = GivenTracks(1)[0];
        _finder.FindAsync(track, Arg.Any<CancellationToken>()).Returns(Found((GenreProposalSource)999));

        GenreLookupJobResult result = await _runner.RunAsync();

        result.Proposed.Should().Be(1);
        await _proposals.DidNotReceiveWithAnyArgs().ApplyAsync(default!, default);
    }

    [Test]
    public async Task RunAsync_NothingFound_SavesThatTheGenreIsUnknown()
    {
        GenreLookupTrackRow track = GivenTracks(1)[0];
        _finder.FindAsync(track, Arg.Any<CancellationToken>()).Returns(new GenreFinding(GenreFindingOutcome.NotFound));

        GenreLookupJobResult result = await _runner.RunAsync();

        result.NotFound.Should().Be(1);
        _saved.Single().Status.Should().Be(GenreLookupStatus.NotFound);
        _saved.Single().Genre.Should().BeNull();
    }

    [Test]
    public async Task RunAsync_Incomplete_SavesNothingSoTheTrackIsLookedUpAgain()
    {
        GenreLookupTrackRow track = GivenTracks(1)[0];
        _finder.FindAsync(track, Arg.Any<CancellationToken>())
            .Returns(new GenreFinding(GenreFindingOutcome.Incomplete));

        GenreLookupJobResult result = await _runner.RunAsync();

        result.Incomplete.Should().Be(1);
        _saved.Should().BeEmpty();
    }

    [Test]
    public async Task RunAsync_MusicBrainzUnavailable_FailsWithItsCode()
    {
        GenreLookupTrackRow track = GivenTracks(1)[0];
        _finder.FindAsync(track, Arg.Any<CancellationToken>())
            .Returns(new GenreFinding(GenreFindingOutcome.Unavailable));

        Func<Task> run = () => _runner.RunAsync();

        (await run.Should().ThrowAsync<JobFailedException>()).Which.Code
            .Should().Be(JobErrorCode.GenreLookupServiceUnavailable);
    }

    [Test]
    public async Task RunAsync_SwitchedOffDuringTheRun_StopsAfterTheTrack()
    {
        IReadOnlyList<GenreLookupTrackRow> tracks = GivenTracks(2);
        _finder.FindAsync(tracks[0], Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _settings.Current = new OnlineMetadataSettings();
            return Found();
        });

        GenreLookupJobResult result = await _runner.RunAsync();

        result.Stopped.Should().BeTrue();
        result.TracksChecked.Should().Be(1);
        await _finder.DidNotReceive().FindAsync(tracks[1], Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task RunAsync_ListsTheTracksNotLookedUpAndThoseLookedUpLongAgo()
    {
        GivenTracks(0);

        await _runner.RunAsync();

        await _repository.Received(1).ListTracksToLookUpAsync(
            GenreLookupRunner.BatchSize,
            Arg.Any<IReadOnlyCollection<Guid>>(),
            _clock.GetUtcNow() - new GenreLookupOptions().LookUpAgainAfter,
            Arg.Any<CancellationToken>());
    }

    private static GenreFinding Found(GenreProposalSource source = GenreProposalSource.MusicBrainzRecording)
    {
        return new GenreFinding(GenreFindingOutcome.Found, "Grunge", source, GenreLookupIdentification.Search);
    }

    private IReadOnlyList<GenreLookupTrackRow> GivenTracks(int count)
    {
        GenreLookupTrackRow[] tracks =
        [
            .. Enumerable.Range(1, count).Select(number => new GenreLookupTrackRow(
                Guid.NewGuid(),
                $"Song {number}",
                "Artist",
                null,
                null,
                null,
                null,
                Guid.NewGuid(),
                $"Song {number}.mp3")),
        ];

        // The first batch has the tracks, the next one nothing.
        _repository.ListTracksToLookUpAsync(
                Arg.Any<int>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns(tracks, (IReadOnlyList<GenreLookupTrackRow>)[]);
        return tracks;
    }
}
