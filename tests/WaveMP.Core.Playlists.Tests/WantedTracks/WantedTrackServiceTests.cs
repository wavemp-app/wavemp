using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Metadata.Matches;
using WaveMP.Core.Playlists.WantedTracks;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Playlists.Tests.WantedTracks;

[TestFixture]
public class WantedTrackServiceTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private IWantedTrackRepository _repository = null!;
    private WantedTrackService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<IWantedTrackRepository>();
        _service = new WantedTrackService(_repository, TimeProvider.System);
    }

    [Test]
    public async Task GetAsync_PossibleMatch_ComparesEachValueByTheRulesOfTheImport()
    {
        WantedTrackRow wanted = new(
            Guid.CreateVersion7(),
            "Get the Party Started",
            "P!nk",
            "Missundaztood (Deluxe Edition)",
            TimeSpan.FromSeconds(200),
            _now,
            null);
        LibrarySongRow song = new(
            Guid.CreateVersion7(),
            "Get The Party Started",
            ["Pink"],
            "Live in Berlin",
            null,
            true);
        _repository.FindAsync(wanted.Id, Arg.Any<CancellationToken>())
            .Returns(new WantedTrackListItem(wanted, [], [new WantedTrackMatchRow(wanted.Id, song.TrackId, 80, _now)]));
        _repository.ListLibrarySongsByIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns([song]);

        WantedTrackItem? item = await _service.GetAsync(wanted.Id);

        item!.Matches.Single().Comparison.Should().Be(new SongComparison(
            SongFieldAgreement.Same,
            SongFieldAgreement.Same,
            SongFieldAgreement.Different,
            SongFieldAgreement.Unknown));
    }

    [Test]
    public void Profiles_WishesOfSeveralProfiles_AreGroupedByProfileWithEachPlaylistOnce()
    {
        var ann = Guid.CreateVersion7();
        var ben = Guid.CreateVersion7();
        var mix = Guid.CreateVersion7();
        var party = Guid.CreateVersion7();
        var road = Guid.CreateVersion7();
        WantedTrackItem item = new(
            new WantedTrackRow(Guid.CreateVersion7(), "Song", null, null, null, _now, null),
            [
                new WantedTrackWish(ann, "Ann", mix, "Mix", _now),
                new WantedTrackWish(ben, "Ben", road, "Road", _now.AddMinutes(1)),
                new WantedTrackWish(ann, "Ann", party, "Party", _now.AddMinutes(2)),
                new WantedTrackWish(ann, "Ann", mix, "Mix", _now.AddMinutes(3)),
            ],
            []);

        item.Profiles.Should().BeEquivalentTo(
            [
                new WantedTrackProfile(
                    ann,
                    "Ann",
                    [new WantedTrackProfilePlaylist(mix, "Mix"), new WantedTrackProfilePlaylist(party, "Party")]),
                new WantedTrackProfile(ben, "Ben", [new WantedTrackProfilePlaylist(road, "Road")]),
            ],
            options => options.WithStrictOrdering());
    }
}
