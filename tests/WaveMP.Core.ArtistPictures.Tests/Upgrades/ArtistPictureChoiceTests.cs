using AwesomeAssertions;
using WaveMP.Core.ArtistPictures.Upgrades;
using WaveMP.Data.Projections;

namespace WaveMP.Core.ArtistPictures.Tests.Upgrades;

[TestFixture]
public class ArtistPictureChoiceTests
{
    private static readonly Guid _artistId = Guid.NewGuid();
    private static readonly DateTimeOffset _stored = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly ArtistStoredPictureRow _uploaded = new(Guid.NewGuid(), _stored);
    private static readonly ArtistStoredPictureRow _online = new(Guid.NewGuid(), _stored);

    [TestCase("Band/artist.jpg")]
    [TestCase("Band/ARTIST.png")]
    [TestCase("artist.webp")]
    public void Choose_PictureFileWithTheFixedName_DoesNothing(string path)
    {
        ArtistPictureChoice.Choose(Sources(Local(path), _uploaded, _online))
            .Should().Be(ArtistPictureUpgradeSource.None);
    }

    [TestCase("Band/folder.jpg")]
    [TestCase("Band/photo.png")]
    [TestCase("Band/artist2.jpg")]
    public void Choose_PictureFileWithAnEarlierName_TakesIt(string path)
    {
        ArtistPictureChoice.Choose(Sources(Local(path), _uploaded, _online))
            .Should().Be(ArtistPictureUpgradeSource.Local);
    }

    [Test]
    public void Choose_UploadedPicture_IsLeftToTheMoveOfUploadedPictures()
    {
        ArtistPictureChoice.Choose(Sources(null, _uploaded, _online)).Should().Be(ArtistPictureUpgradeSource.None);
    }

    [Test]
    public void Choose_OnlyAnOnlinePicture_TakesIt()
    {
        ArtistPictureChoice.Choose(Sources(null, null, _online)).Should().Be(ArtistPictureUpgradeSource.Online);
    }

    [Test]
    public void Choose_NoPicture_DoesNothingAndNeverTakesTheCoversOfItsAlbums()
    {
        ArtistPictureChoice.Choose(Sources(null, null, null)).Should().Be(ArtistPictureUpgradeSource.None);
    }

    private static ArtistLocalPictureRow Local(string path)
    {
        return new ArtistLocalPictureRow(Guid.NewGuid(), Guid.NewGuid(), path, 100, _stored);
    }

    private static ArtistPictureSources Sources(
        ArtistLocalPictureRow? local,
        ArtistStoredPictureRow? uploaded,
        ArtistStoredPictureRow? online)
    {
        return new ArtistPictureSources(_artistId, local, uploaded, online);
    }
}
