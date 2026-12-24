using AwesomeAssertions;
using WaveMP.Core.CdRips.Metadata;
using WaveMP.Core.OnlineMetadata.Clients;

namespace WaveMP.Core.CdRips.Tests.Metadata;

[TestFixture]
public class DiscReleaseChooserTests
{
    private const string DiscId = "PQ02DnwdDaxgWEFSpAzI_IVBL3o-";
    private static readonly Guid _band = Guid.Parse("675c1c5e-5625-4a5e-97a2-b02aab5db2fc");
    private static readonly Guid _guest = Guid.Parse("1b8e3a6e-0000-4000-8000-000000000002");

    [Test]
    public void Choose_MediumWithTheDiscId_ComesBeforeAnOfficialReleaseOfTheFuzzyLookup()
    {
        MusicBrainzDiscRelease fuzzy = Release("Fuzzy", "Official", Medium(1, discId: null, "A", "B"));
        MusicBrainzDiscRelease exact = Release("Exact", "Bootleg", Medium(1, DiscId, "A", "B"));

        DiscChoice? choice = DiscReleaseChooser.Choose([fuzzy, exact], DiscId, [1, 2]);

        choice!.Release.Title.Should().Be("Exact");
    }

    [Test]
    public void Choose_SameDiscOnSeveralReleases_TakesTheOfficialOneThenTheOrderOfMusicBrainz()
    {
        MusicBrainzDiscRelease promotion = Release("Promo", "Promotion", Medium(1, DiscId, "A", "B"));
        MusicBrainzDiscRelease first = Release("First", "Official", Medium(1, DiscId, "A", "B"));
        MusicBrainzDiscRelease second = Release("Second", "Official", Medium(1, DiscId, "A", "B"));

        DiscReleaseChooser.Choose([promotion, first, second], DiscId, [1, 2])!.Release.Title.Should().Be("First");
    }

    [Test]
    public void Choose_OtherNumberOfTracks_TakesNothing()
    {
        MusicBrainzDiscRelease release = Release("Album", "Official", Medium(1, DiscId, "A", "B", "C"));

        DiscReleaseChooser.Choose([release], DiscId, [1, 2]).Should().BeNull();
    }

    [Test]
    public void Choose_Release_MapsTitlesArtistsAndIdsToTheTrackNumbersOfTheDisc()
    {
        MusicBrainzDiscRelease release = Release("Album", "Official", Medium(1, DiscId, "First", "Second"));

        DiscMetadata metadata = DiscReleaseChooser.Choose([release], DiscId, [3, 4])!.Metadata;

        metadata.Album.Should().Be("Album");
        metadata.Date.Should().Be("1999-03-01");
        metadata.ReleaseId.Should().Be(release.Id);
        metadata.AlbumArtist!.Text.Should().Be("Band");
        metadata.AlbumArtist.MusicBrainzIds.Should().Equal(_band);
        metadata.DiscNumber.Should().BeNull();
        metadata.IsCompilation.Should().BeFalse();
        DiscTrackMetadata second = metadata.TrackOf(4);
        second.Title.Should().Be("Second");
        second.Artist!.Text.Should().Be("Band & Guest");
        second.Artist.Names.Should().Equal("Band", "Guest");
        second.Artist.MusicBrainzIds.Should().Equal(_band, _guest);
        second.RecordingId.Should().NotBeNull();
        second.ReleaseTrackId.Should().NotBeNull();
    }

    [Test]
    public void Choose_TrackWithoutCredit_TakesTheArtistsOfTheRecordingThenOfTheRelease()
    {
        MusicBrainzDiscMedium medium = new()
        {
            Position = 1,
            Discs = [new MusicBrainzDisc { Id = DiscId }],
            Tracks =
            [
                new MusicBrainzDiscTrack
                {
                    Id = Guid.NewGuid(),
                    Position = 1,
                    Title = "Recorded",
                    Recording = new MusicBrainzDiscRecording
                    {
                        Id = Guid.NewGuid(),
                        ArtistCredit = [Credit("Singer", Guid.NewGuid())],
                    },
                },
                new MusicBrainzDiscTrack { Id = Guid.NewGuid(), Position = 2, Title = "Plain" },
            ],
        };

        DiscMetadata metadata = DiscReleaseChooser.Choose([Release("Album", "Official", medium)], DiscId, [1, 2])!
            .Metadata;

        metadata.TrackOf(1).Artist!.Text.Should().Be("Singer");
        metadata.TrackOf(2).Artist!.Text.Should().Be("Band");
    }

    [Test]
    public void Choose_SecondDiscOfTwo_NumbersTheDisc()
    {
        MusicBrainzDiscRelease release = Release(
            "Double",
            "Official",
            Medium(1, "OtherDiscId", "A", "B"),
            Medium(2, DiscId, "C", "D"));

        DiscMetadata metadata = DiscReleaseChooser.Choose([release], DiscId, [1, 2])!.Metadata;

        metadata.DiscNumber.Should().Be(2);
        metadata.DiscCount.Should().Be(2);
        metadata.TrackOf(1).Title.Should().Be("C");
    }

    [Test]
    public void Choose_ReleaseOfVariousArtists_IsACompilation()
    {
        MusicBrainzDiscRelease release = Release("Hits", "Official", Medium(1, DiscId, "A", "B"));
        release = new MusicBrainzDiscRelease
        {
            Id = release.Id,
            Title = release.Title,
            Status = release.Status,
            ArtistCredit = [Credit("Various Artists", DiscReleaseChooser.VariousArtistsId)],
            Media = release.Media,
        };

        DiscReleaseChooser.Choose([release], DiscId, [1, 2])!.Metadata.IsCompilation.Should().BeTrue();
    }

    [Test]
    public void CreditOf_ArtistWithoutId_KeepsTheNamesWithoutIds()
    {
        DiscCredit? credit = DiscReleaseChooser.CreditOf(
        [
            new MusicBrainzCredit
            {
                Name = "Band",
                JoinPhrase = " feat. ",
                Artist = new MusicBrainzCreditArtist { Id = _band },
            },
            new MusicBrainzCredit { Name = "Guest" },
        ]);

        credit!.Text.Should().Be("Band feat. Guest");
        credit.MusicBrainzIds.Should().BeEmpty();
    }

    private static MusicBrainzDiscRelease Release(string title, string status, params MusicBrainzDiscMedium[] media)
    {
        return new MusicBrainzDiscRelease
        {
            Id = Guid.NewGuid(),
            Title = title,
            Status = status,
            Date = "1999-03-01",
            ArtistCredit = [Credit("Band", _band)],
            Media = media,
        };
    }

    private static MusicBrainzDiscMedium Medium(int position, string? discId, params string[] titles)
    {
        return new MusicBrainzDiscMedium
        {
            Position = position,
            Format = "CD",
            Discs = discId is null ? [] : [new MusicBrainzDisc { Id = discId }],
            Tracks =
            [
                .. titles.Select((title, index) => new MusicBrainzDiscTrack
                {
                    Id = Guid.NewGuid(),
                    Position = index + 1,
                    Title = title,
                    ArtistCredit = index == 1
                        ? [Credit("Band", _band, " & "), Credit("Guest", _guest)]
                        : [Credit("Band", _band)],
                    Recording = new MusicBrainzDiscRecording { Id = Guid.NewGuid(), Title = title },
                }),
            ],
        };
    }

    private static MusicBrainzCredit Credit(string name, Guid id, string joinPhrase = "")
    {
        return new MusicBrainzCredit
        {
            Name = name,
            JoinPhrase = joinPhrase,
            Artist = new MusicBrainzCreditArtist { Id = id, Name = name },
        };
    }
}
