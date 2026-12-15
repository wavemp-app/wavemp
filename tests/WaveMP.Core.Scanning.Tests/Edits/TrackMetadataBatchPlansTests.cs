using AwesomeAssertions;
using WaveMP.Core.Metadata.Artists;
using WaveMP.Core.Metadata.Tags;
using WaveMP.Core.Scanning.Edits;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Scanning.Tests.Edits;

[TestFixture]
public class TrackMetadataBatchPlansTests
{
    [Test]
    public void Share_SameValues_AreSharedWithTheirValue()
    {
        TrackMetadataSelection selection = TrackMetadataBatchPlans.Share([
            Track(album: "Album", year: 2001, genre: "Rock"),
            Track(album: " Album ", year: 2001, genre: "Rock"),
        ]);

        selection.Album.Should().Be(new SharedMetadataValue<string>(true, "Album"));
        selection.Year.Should().Be(new SharedMetadataValue<int?>(true, 2001));
        selection.Genre.Should().Be(new SharedMetadataValue<string>(true, "Rock"));
        selection.Mood.Should().Be(new SharedMetadataValue<string>(true, null));
        selection.Artists.IsShared.Should().BeTrue();
        selection.Artists.Value.Should().Equal(new ArtistName("Band"));
    }

    [Test]
    public void Share_DifferentValues_AreDifferentWithoutValue()
    {
        TrackMetadataSelection selection = TrackMetadataBatchPlans.Share([
            Track(album: "One", year: 2001, artists: [new ArtistName("Band")]),
            Track(
                album: "Two",
                year: null,
                artists: [new ArtistName("Band"), new ArtistName("Guest", ArtistRole.Featured)]),
        ]);

        selection.Album.Should().Be(SharedMetadataValue<string>.Different);
        selection.Year.Should().Be(SharedMetadataValue<int?>.Different);
        selection.Artists.IsShared.Should().BeFalse();
        selection.Artists.Value.Should().BeNull();
    }

    [Test]
    public void Share_ArtistsDifferOnlyInTheirRole_AreDifferent()
    {
        TrackMetadataSelection selection = TrackMetadataBatchPlans.Share([
            Track(artists: [new ArtistName("Band"), new ArtistName("Guest", ArtistRole.Featured)]),
            Track(artists: [new ArtistName("Band"), new ArtistName("Guest")]),
        ]);

        selection.Artists.IsShared.Should().BeFalse();
    }

    [Test]
    public void Share_AlbumArtistsInAnotherOrder_AreDifferent()
    {
        TrackMetadataSelection selection = TrackMetadataBatchPlans.Share([
            Track(albumArtists: ["One", "Two"]),
            Track(albumArtists: ["Two", "One"]),
        ]);

        selection.AlbumArtists.IsShared.Should().BeFalse();
    }

    [Test]
    public void PlanFor_OnlyTheChangedFieldsWhoseValueDiffers()
    {
        TagChanges changes = TrackMetadataEditor.Normalize(new TagChanges
        {
            Album = new TagChange<string?>("Album"),
            Year = new TagChange<int?>(2020),
            Genre = new TagChange<string?>("Jazz"),
        });

        TagChanges plan = TrackMetadataBatchPlans.PlanFor(
            Track(album: "Album", year: 2001, genre: "Rock"),
            changes,
            null);

        plan.Album.Should().BeNull();
        plan.Year.Should().Be(new TagChange<int?>(2020));
        plan.Genre.Should().Be(new TagChange<string?>("Jazz"));
        plan.TrackNumber.Should().BeNull();
        plan.Mood.Should().BeNull();
        plan.ArtistCredits.Should().BeNull();
    }

    [Test]
    public void PlanFor_TrackWithEveryValue_IsEmpty()
    {
        TagChanges changes = TrackMetadataEditor.Normalize(new TagChanges
        {
            Album = new TagChange<string?>("  Album "),
            ArtistCredits = new TagChange<IReadOnlyList<ArtistName>>([new ArtistName("Band")]),
            AlbumArtistCredits = new TagChange<IReadOnlyList<string>>(["Band"]),
        });

        TrackMetadataBatchPlans.PlanFor(Track(album: "Album", trackNumber: 4), changes, number: 4).IsEmpty
            .Should().BeTrue();
    }

    [Test]
    public void PlanFor_RemovedValue_ChangesOnlyTracksThatHaveOne()
    {
        TagChanges changes = TrackMetadataEditor.Normalize(new TagChanges { Mood = new TagChange<string?>("") });

        TrackMetadataBatchPlans.PlanFor(Track(mood: "Sad"), changes, null).Mood
            .Should().Be(new TagChange<string?>(null));
        TrackMetadataBatchPlans.PlanFor(Track(mood: null), changes, null).IsEmpty.Should().BeTrue();
    }

    [Test]
    public void PlanFor_ChangedRoleOfAnArtist_ChangesTheArtists()
    {
        IReadOnlyList<ArtistName> artists = [new ArtistName("Band"), new ArtistName("Guest", ArtistRole.Featured)];
        TagChanges changes = TrackMetadataEditor.Normalize(new TagChanges
        {
            ArtistCredits = new TagChange<IReadOnlyList<ArtistName>>(artists),
        });

        TagChanges plan = TrackMetadataBatchPlans.PlanFor(
            Track(artists: [new ArtistName("Band"), new ArtistName("Guest")]),
            changes,
            null);

        plan.ArtistCredits!.Value.Value.Should().Equal(artists);
    }

    [Test]
    public void PlanFor_Number_IsTheNumberInTheSelectionUnlessTheTrackHasIt()
    {
        TrackMetadataBatchPlans.PlanFor(Track(trackNumber: 3), TagChanges.None, number: 1).TrackNumber
            .Should().Be(new TagChange<int?>(1));
        TrackMetadataBatchPlans.PlanFor(Track(trackNumber: 3), TagChanges.None, number: 3).IsEmpty
            .Should().BeTrue();
    }

    [Test]
    public void Restrict_DropsTheTitleTheTrackNumberAndTheSingleTextArtists()
    {
        TagChanges restricted = TrackMetadataBatchPlans.Restrict(new TagChanges
        {
            Title = new TagChange<string?>("Same title for all"),
            Artist = new TagChange<string?>("Text"),
            AlbumArtist = new TagChange<string?>("Text"),
            TrackNumber = new TagChange<int?>(1),
            TrackCount = new TagChange<int?>(9),
            Genre = new TagChange<string?>("Rock"),
        });

        restricted.Should().Be(new TagChanges { Genre = new TagChange<string?>("Rock") });
    }

    [Test]
    public void Requested_ListsTheFieldsInTheirFixedOrder()
    {
        TagChanges changes = new()
        {
            Mood = new TagChange<string?>("Sad"),
            ArtistCredits = new TagChange<IReadOnlyList<ArtistName>>([]),
            Year = new TagChange<int?>(2020),
        };

        TrackMetadataBatchPlans.Requested(changes, numbered: true, cover: true).Should().Equal(
            TrackMetadataBatchField.Artists,
            TrackMetadataBatchField.Year,
            TrackMetadataBatchField.TrackNumber,
            TrackMetadataBatchField.Mood,
            TrackMetadataBatchField.Cover);
    }

    private static TrackMetadata Track(
        string? album = null,
        int? year = null,
        string? genre = null,
        string? mood = null,
        int? trackNumber = null,
        IReadOnlyList<ArtistName>? artists = null,
        IReadOnlyList<string>? albumArtists = null)
    {
        return new TrackMetadata(
            Guid.CreateVersion7(),
            TrackMetadataStatus.Editable,
            "Song.mp3",
            "Song",
            "Band",
            album,
            "Band",
            year,
            trackNumber,
            null,
            genre,
            artists ?? [new ArtistName("Band")],
            albumArtists ?? ["Band"],
            Mood: mood);
    }
}
