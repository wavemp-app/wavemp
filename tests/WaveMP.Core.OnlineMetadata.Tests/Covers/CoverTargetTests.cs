using AwesomeAssertions;
using WaveMP.Core.OnlineMetadata.Covers;
using WaveMP.Data.Projections;

namespace WaveMP.Core.OnlineMetadata.Tests.Covers;

[TestFixture]
public class CoverTargetTests
{
    private static readonly Guid _sourceId = Guid.NewGuid();
    private static readonly Guid _albumId = Guid.NewGuid();

    [Test]
    public void ForAlbum_Always_IsTheAlbumWithoutAFolder()
    {
        var target = CoverTarget.ForAlbum(_albumId);

        // The cover of an album is kept by the id of the album, never as a picture in a folder it may share.
        target.Should().Be(new CoverTarget(_albumId, null, Guid.Empty, "", ""));
    }

    [Test]
    public void ForTrack_SongOfAnAlbum_IsTheOwnPictureOfTheSong()
    {
        var trackId = Guid.NewGuid();
        OnlineTrackRow row = new(trackId, _sourceId, "Band/Album", "01 Song", _albumId, null);

        var target = CoverTarget.ForTrack(row);

        // The cover found for a song is the picture of the song (Song.jpg), never the picture of its album.
        target.Should().Be(new CoverTarget(null, trackId, _sourceId, "Band/Album", "01 Song"));
    }

    [Test]
    public void ForTrack_WithoutAlbum_IsTheCoverOfTheSong()
    {
        var trackId = Guid.NewGuid();
        OnlineTrackRow row = new(trackId, _sourceId, "", "Song", null, null);

        var target = CoverTarget.ForTrack(row);

        target.Should().Be(new CoverTarget(null, trackId, _sourceId, "", "Song"));
    }
}
