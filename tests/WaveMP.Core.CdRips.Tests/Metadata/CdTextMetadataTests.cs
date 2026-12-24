using AwesomeAssertions;
using WaveMP.Core.CdRips.Metadata;
using WaveMP.Data.Entities;

namespace WaveMP.Core.CdRips.Tests.Metadata;

[TestFixture]
public class CdTextMetadataTests
{
    [Test]
    public void Of_CdText_TakesTheAlbumAndTheTracksAndThePerformerOfTheAlbumForTracksWithoutOne()
    {
        CdRip rip = Rip(
            "Album",
            "Band",
            Track(1, "First", null),
            Track(2, "Second", "Guest"));

        DiscMetadata metadata = CdTextMetadata.Of(rip);

        CdTextMetadata.HasText(rip).Should().BeTrue();
        metadata.Album.Should().Be("Album");
        metadata.AlbumArtist!.Text.Should().Be("Band");
        metadata.ReleaseId.Should().BeNull();
        metadata.TrackOf(1).Title.Should().Be("First");
        metadata.TrackOf(1).Artist!.Text.Should().Be("Band");
        metadata.TrackOf(2).Artist!.Text.Should().Be("Guest");
        metadata.TrackOf(2).Artist!.MusicBrainzIds.Should().BeEmpty();
    }

    [Test]
    public void HasText_DiscWithoutCdText_IsFalse()
    {
        CdTextMetadata.HasText(Rip(null, " ", Track(1, null, null))).Should().BeFalse();
    }

    private static CdRip Rip(string? title, string? performer, params CdRipTrack[] tracks)
    {
        return new CdRip
        {
            DiscId = "x",
            FirstTrack = 1,
            LeadOutOffset = 1000,
            CdTextAlbumTitle = title,
            CdTextAlbumPerformer = performer,
            Status = CdRipStatus.Queued,
            CreatedAt = DateTimeOffset.UnixEpoch,
            UpdatedAt = DateTimeOffset.UnixEpoch,
            Tracks = [.. tracks],
        };
    }

    private static CdRipTrack Track(int number, string? title, string? performer)
    {
        return new CdRipTrack
        {
            Number = number,
            Offset = 150 * number,
            Sectors = 150,
            CdTextTitle = title,
            CdTextPerformer = performer,
        };
    }
}
