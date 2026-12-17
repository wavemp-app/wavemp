using AwesomeAssertions;
using WaveMP.Core.Imports.Pipelines;
using WaveMP.Core.Metadata.Tags;

namespace WaveMP.Core.Imports.Tests.Pipelines;

[TestFixture]
public class ImportTargetsTests
{
    private const string Template = "{AlbumArtist}/{Album}/{TrackNumber:00} {Title}";

    [Test]
    public void PathOf_FullTags_FollowsTheTemplateWithTheExtensionInLowerCase()
    {
        MediaTags tags = new()
        {
            Title = "Song",
            Artist = "Singer",
            AlbumArtist = "Band",
            Album = "Album",
            TrackNumber = 3,
        };

        string? path = ImportTargets.PathOf(Template, tags, "upload.FLAC", 2000);

        path.Should().Be("Band/Album/03 Song.flac");
    }

    [Test]
    public void PathOf_NoTags_UsesTheNameOfTheUploadedFile()
    {
        string? path = ImportTargets.PathOf(Template, MediaTags.Empty, "Artist - Song.mp3", 2000);

        path.Should().Be("Artist - Song.mp3");
    }

    [Test]
    public void PathOf_NoAlbumArtist_TakesTheArtist()
    {
        MediaTags tags = new() { Title = "Song", Artist = "Singer", Album = "Album" };

        string? path = ImportTargets.PathOf(Template, tags, "x.mp3", 2000);

        path.Should().Be("Singer/Album/Song.mp3");
    }

    [Test]
    public void PathOf_InvalidTemplate_UsesTheDefaultTemplate()
    {
        MediaTags tags = new() { Title = "Song", AlbumArtist = "Band", Album = "Album", TrackNumber = 1 };

        string? path = ImportTargets.PathOf("{Unknown}", tags, "x.mp3", 2000);

        path.Should().Be("Band/Album/01 Song.mp3");
    }

    [Test]
    public void PathOf_NamesWithCharactersThatPathsCannotHold_ReplacesThem()
    {
        MediaTags tags = new() { Title = "A/B: C?", AlbumArtist = "AC/DC", Album = "Live" };

        string path = ImportTargets.PathOf(Template, tags, "x.mp3", 2000)!;

        path.Split('/').Should().HaveCount(3);
        path.Should().NotContainAny(":", "?");
    }

    [Test]
    public void PathOf_LongerThanTheScanAllows_ReturnsNull()
    {
        MediaTags tags = new() { Title = new string('t', 200), AlbumArtist = "Band", Album = "Album" };

        string? path = ImportTargets.PathOf(Template, tags, "x.mp3", 50);

        path.Should().BeNull();
    }

    [Test]
    public void KeysOf_ArtistAndTitle_ReturnsTheirNameKeys()
    {
        MediaTags tags = new() { Title = "Don't Stop!", Artist = "K.Flay", ArtistValues = ["K.Flay", "Guest"] };

        ImportTargets.KeysOf(tags, "x.mp3").Should().Be(("kflay", "dontstop"));
    }

    [Test]
    public void KeysOf_NoTitleTag_TakesTheFileName()
    {
        MediaTags tags = new() { Artist = "Band" };

        ImportTargets.KeysOf(tags, "Song.mp3").Should().Be(("band", "song"));
    }

    [Test]
    public void KeysOf_NoArtist_ReturnsNull()
    {
        MediaTags tags = new() { Title = "Song" };

        ImportTargets.KeysOf(tags, "Song.mp3").Should().BeNull();
    }
}
