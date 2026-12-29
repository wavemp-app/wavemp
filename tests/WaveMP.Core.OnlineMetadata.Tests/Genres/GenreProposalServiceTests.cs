using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Metadata.Tags;
using WaveMP.Core.OnlineMetadata.Genres;
using WaveMP.Core.Organizing.Automatic;
using WaveMP.Core.Scanning.Edits;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.OnlineMetadata.Tests.Genres;

/// <summary>
/// Applying and dismissing proposed genres through the metadata editor of several tracks.
/// </summary>
[TestFixture]
public class GenreProposalServiceTests
{
    private IGenreLookupRepository _repository = null!;
    private ITrackMetadataBatchEditor _editor = null!;
    private IAutoOrganizeService _autoOrganize = null!;
    private GenreProposalService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<IGenreLookupRepository>();
        _editor = Substitute.For<ITrackMetadataBatchEditor>();
        _autoOrganize = Substitute.For<IAutoOrganizeService>();
        _service = new GenreProposalService(
            _repository,
            _editor,
            _autoOrganize,
            NullLogger<GenreProposalService>.Instance);
        _editor.UpdateAsync(Arg.Any<TrackMetadataBatchRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
            new TrackMetadataBatchResult(
            [
                .. call.Arg<TrackMetadataBatchRequest>().TrackIds.Select(id =>
                    new TrackMetadataBatchItem(id, TrackMetadataBatchOutcome.Written, [TrackMetadataBatchField.Genre])),
            ]));
    }

    [Test]
    public async Task ApplyAsync_WritesEachGenreIntoItsTracksAtOnce()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();
        GivenProposals(Proposal(first, "Grunge"), Proposal(second, "Rock"), Proposal(third, "Grunge"));

        GenreProposalApplyResult result = await _service.ApplyAsync([first, second, third]);

        result.Items.Should().Equal(
            new GenreProposalApplyItem(first, GenreProposalApplyOutcome.Applied, "Grunge"),
            new GenreProposalApplyItem(second, GenreProposalApplyOutcome.Applied, "Rock"),
            new GenreProposalApplyItem(third, GenreProposalApplyOutcome.Applied, "Grunge"));
        await _editor.Received(1).UpdateAsync(
            Arg.Is<TrackMetadataBatchRequest>(request =>
                request.TrackIds.SequenceEqual(new[] { first, third })
                && request.Changes.Genre == new TagChange<string?>("Grunge")),
            Arg.Any<CancellationToken>());
        await _editor.Received(1).UpdateAsync(
            Arg.Is<TrackMetadataBatchRequest>(request => request.TrackIds.SequenceEqual(new[] { second })),
            Arg.Any<CancellationToken>());
        await _repository.Received(1).SetProposalStatusAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 3),
            GenreLookupStatus.Applied,
            Arg.Any<CancellationToken>());
        await _autoOrganize.Received(1).EnqueueAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 3),
            AutoOrganizeTrigger.MetadataEdit,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ApplyAsync_TrackWithoutProposal_IsSkipped()
    {
        var track = Guid.NewGuid();
        GivenProposals();

        GenreProposalApplyResult result = await _service.ApplyAsync([track]);

        result.Items.Single().Should()
            .Be(new GenreProposalApplyItem(track, GenreProposalApplyOutcome.NoProposal, null));
        await _editor.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
        await _repository.DidNotReceiveWithAnyArgs().SetProposalStatusAsync(default!, default, default);
    }

    [TestCase(TrackMetadataBatchOutcome.NoAudio, GenreProposalApplyOutcome.NoAudio)]
    [TestCase(TrackMetadataBatchOutcome.NotWritable, GenreProposalApplyOutcome.NotWritable)]
    [TestCase(TrackMetadataBatchOutcome.NotFound, GenreProposalApplyOutcome.NotFound)]
    [TestCase(TrackMetadataBatchOutcome.Unchanged, GenreProposalApplyOutcome.Applied)]
    public async Task ApplyAsync_OutcomeOfTheEditor_IsReported(
        TrackMetadataBatchOutcome written,
        GenreProposalApplyOutcome expected)
    {
        var track = Guid.NewGuid();
        GivenProposals(Proposal(track, "Grunge"));
        _editor.UpdateAsync(Arg.Any<TrackMetadataBatchRequest>(), Arg.Any<CancellationToken>())
            .Returns(new TrackMetadataBatchResult([new TrackMetadataBatchItem(track, written, [])]));

        GenreProposalApplyResult result = await _service.ApplyAsync([track]);

        result.Items.Single().Outcome.Should().Be(expected);
        int closed = expected == GenreProposalApplyOutcome.Applied ? 1 : 0;
        await _repository.Received(closed).SetProposalStatusAsync(
            Arg.Any<IReadOnlyCollection<Guid>>(),
            GenreLookupStatus.Applied,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ApplyAsync_TooManyTracks_IsRefused()
    {
        Func<Task> apply = () => _service.ApplyAsync(
            [.. Enumerable.Range(0, IGenreProposalService.MaxTracks + 1).Select(_ => Guid.NewGuid())]);

        await apply.Should().ThrowAsync<ArgumentException>();
    }

    [Test]
    public async Task DismissAsync_OpenProposal_IsDismissed()
    {
        var track = Guid.NewGuid();
        GivenProposals(Proposal(track, "Grunge"));
        _repository.SetProposalStatusAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                GenreLookupStatus.Dismissed,
                Arg.Any<CancellationToken>())
            .Returns(1);

        bool dismissed = await _service.DismissAsync(track);

        dismissed.Should().BeTrue();
    }

    [Test]
    public async Task DismissAsync_WithoutProposal_IsFalse()
    {
        GivenProposals();

        bool dismissed = await _service.DismissAsync(Guid.NewGuid());

        dismissed.Should().BeFalse();
        await _repository.DidNotReceiveWithAnyArgs().SetProposalStatusAsync(default!, default, default);
    }

    private static GenreProposalRow Proposal(Guid track, string genre)
    {
        return new GenreProposalRow(
            track,
            genre,
            GenreProposalSource.MusicBrainzRecording,
            GenreLookupIdentification.Search,
            DateTimeOffset.UnixEpoch);
    }

    private void GivenProposals(params GenreProposalRow[] proposals)
    {
        _repository.FindProposalsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => proposals
                .Where(proposal => call.Arg<IReadOnlyCollection<Guid>>().Contains(proposal.TrackId))
                .ToDictionary(proposal => proposal.TrackId));
    }
}
