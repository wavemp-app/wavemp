using AwesomeAssertions;
using WaveMP.Core.Metadata.Resolutions;
using WaveMP.Core.Scanning.Groupings;
using WaveMP.Core.Scanning.Processors;
using WaveMP.Core.Scanning.Selections;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Scanning.Tests.Processors;

[TestFixture]
public class FolderProcessorTests
{
    [Test]
    public void Process_FolderWithTracksAndPictures_BuildsTracksWithTheirPrimaryFiles()
    {
        MediaFile mp3 = Audio("Band/Album/01 - One.mp3", lossless: false);
        MediaFile flac = Audio("Band/Album/01 - One.flac", lossless: true);
        MediaFile video = TestFiles.Create("Band/Album/01 - One.mkv", configure: file => file.Duration = null);
        MediaFile cover = TestFiles.Create("Band/Album/cover.jpg");

        ProcessedFolder folder = FolderProcessor.Process("Band/Album", [mp3, flac, video, cover]);

        ProcessedTrack track = folder.Tracks.Should().ContainSingle().Subject;
        track.PrimaryAudio.Should().BeSameAs(flac);
        track.PrimaryVideo.Should().BeSameAs(video);
        track.Duration.Should().Be(TimeSpan.FromSeconds(3));
        track.Metadata.Title.Should().Be("One");
        track.Metadata.TitleSource.Should().Be(TrackMetadataSource.Path);
        track.Metadata.TrackNumber.Should().Be(1);
        track.Album!.AlbumArtist.Should().Be("Band");
        folder.PictureGroups.Should().ContainSingle().Which.NormalizedBaseName.Should().Be("COVER");
    }

    [Test]
    public void Process_ProtectedFileNextToAPlayableOne_IsNeverPlayed()
    {
        // The protected file is lossless, so the quality rule alone would choose it.
        MediaFile protectedAudio = Audio("Band/Song.m4p", lossless: true, Protect);
        MediaFile mp3 = Audio("Band/Song.mp3", lossless: false);
        MediaFile protectedVideo = TestFiles.Create("Band/Song.mp4", configure: Protect);

        ProcessedFolder folder = FolderProcessor.Process(
            "Band",
            [protectedAudio, mp3, protectedVideo],
            new Dictionary<string, FileChoices> { ["SONG"] = new(protectedAudio.Id, protectedVideo.Id) });

        ProcessedTrack track = folder.Tracks.Should().ContainSingle().Subject;
        track.PrimaryAudio.Should().BeSameAs(mp3);
        track.PrimaryVideo.Should().BeNull();
        track.Group.Files.Should().HaveCount(3);
        folder.PictureGroups.Should().BeEmpty();
    }

    [Test]
    public void Process_OnlyProtectedFiles_FormNoTrack()
    {
        MediaFile protectedAudio = Audio("Band/Song.m4p", lossless: false, Protect);
        MediaFile picture = TestFiles.Create("Band/Song.jpg");
        MediaFile other = Audio("Band/Other.mp3", lossless: false);

        ProcessedFolder folder = FolderProcessor.Process("Band", [protectedAudio, picture, other]);

        folder.Tracks.Should().ContainSingle().Which.PrimaryAudio.Should().BeSameAs(other);
        folder.PictureGroups.Should().ContainSingle().Which.Files.Should().BeEquivalentTo([protectedAudio, picture]);
    }

    [Test]
    public void FileGroup_ProtectedFiles_AreNoneOfThePlayableFiles()
    {
        MediaFile protectedAudio = Audio("Song.m4p", lossless: false, Protect);
        MediaFile unreadable = Audio("Song.flac", lossless: true, file => file.Issue = MediaFileIssue.Unreadable);

        FileGroup group = new("SONG", "Song", [protectedAudio, unreadable]);

        group.Audio.Should().Equal(unreadable);
        group.IsTrack.Should().BeTrue();
        new FileGroup("SONG", "Song", [protectedAudio]).IsTrack.Should().BeFalse();
    }

    [Test]
    public void Process_TagsOfThePrimaryFile_DecideTheMetadata()
    {
        MediaFile tagged = Audio("Wrong/Folder/x.flac", lossless: true, file => file.Tags = new MediaFileTags
        {
            Title = "Real",
            Artist = "Artist",
            Album = "Album",
        });
        MediaFile other = Audio("Wrong/Folder/x.mp3", lossless: false, file => file.Tags = new MediaFileTags
        {
            Title = "Other",
        });

        ProcessedTrack track = FolderProcessor.Process("Wrong/Folder", [other, tagged]).Tracks.Single();

        track.Metadata.Title.Should().Be("Real");
        track.Metadata.TitleSource.Should().Be(TrackMetadataSource.Tags);
        track.Album!.Title.Should().Be("Album");
    }

    [TestCase(TitleCleaningMode.None, "ALAN WALKER - Faded")]
    [TestCase(TitleCleaningMode.ExactArtistTag, "ALAN WALKER - Faded")]
    [TestCase(TitleCleaningMode.LooseArtist, "Faded")]
    public void Process_TitleCleaning_RemovesTheArtistAsTheModeAsks(TitleCleaningMode mode, string title)
    {
        MediaFile tagged = Audio("Alan Walker/x.mp3", lossless: false, file => file.Tags = new MediaFileTags
        {
            Title = "ALAN WALKER - Faded",
            Artist = "Alan Walker",
        });

        ProcessedTrack track = FolderProcessor.Process("Alan Walker", [tagged], titleCleaning: mode).Tracks.Single();

        track.Metadata.Title.Should().Be(title);
        tagged.Tags.Title.Should().Be("ALAN WALKER - Faded");
    }

    [Test]
    public void Process_SeveralArtistsInOneFolder_MakesAnAlbumPerArtist()
    {
        MediaFile first = Audio("Hits/a.mp3", false, file => file.Tags = new MediaFileTags
        {
            Artist = "A",
            Album = "Hits",
        });
        MediaFile second = Audio("Hits/b.mp3", false, file => file.Tags = new MediaFileTags
        {
            Artist = "B",
            Album = "Hits",
        });

        ProcessedFolder folder = FolderProcessor.Process("Hits", [first, second]);

        folder.Tracks.Select(track => track.Album!.AlbumArtist).Should().BeEquivalentTo("A", "B");
        folder.Tracks.Select(track => track.Album!.Key).Distinct().Should().HaveCount(2);
    }

    [Test]
    public void Process_TracksWithoutArtist_ShareAnAlbumOnlyWithinTheirAlbumFolder()
    {
        // Only files in the folder of a source (or a disc folder in it) have no artist from their path.
        static MediaFile Untitled(string path) => Audio(path, false, file => file.Tags = new MediaFileTags
        {
            Album = "Hits",
        });
        var source = Guid.NewGuid();

        AlbumAssignment root = FolderProcessor.Process(string.Empty, [Untitled("a.mp3")], sourceId: source)
            .Tracks.Single().Album!;
        string disc = FolderProcessor.Process("CD2", [Untitled("CD2/b.mp3")], sourceId: source)
            .Tracks.Single().Album!.Key;
        string otherSource = FolderProcessor.Process(string.Empty, [Untitled("a.mp3")], sourceId: Guid.NewGuid())
            .Tracks.Single().Album!.Key;

        root.AlbumArtist.Should().BeNull();
        disc.Should().Be(root.Key);
        otherSource.Should().NotBe(root.Key);
    }

    [Test]
    public void Process_CompilationFlag_FormsOneAlbumPerAlbumFolderAndSource()
    {
        static MediaFile Flagged(string path, string artist) => Audio(path, false, file => file.Tags = new MediaFileTags
        {
            Artist = artist,
            Album = "Hits",
            IsCompilation = true,
        });
        var source = Guid.NewGuid();

        ProcessedFolder first = FolderProcessor.Process(
            "Hits/CD1",
            [Flagged("Hits/CD1/a.mp3", "A"), Flagged("Hits/CD1/b.mp3", "B")],
            sourceId: source);
        AlbumAssignment second = FolderProcessor.Process("Hits/CD2", [Flagged("Hits/CD2/c.mp3", "C")], sourceId: source)
            .Tracks.Single().Album!;
        AlbumAssignment otherSource = FolderProcessor.Process(
            "Hits/CD2",
            [Flagged("Hits/CD2/c.mp3", "C")],
            sourceId: Guid.NewGuid()).Tracks.Single().Album!;

        second.AlbumArtist.Should().BeNull();
        first.Tracks.Should().AllSatisfy(track => track.Album!.Key.Should().Be(second.Key));
        otherSource.Key.Should().NotBe(second.Key);
    }

    [TestCase(false, null)]
    [TestCase(true, "A")]
    public void Process_FilesWithDifferentFlags_FollowThePrimaryAudioFile(bool selectLossy, string? expectedArtist)
    {
        MediaFile flagged = Audio("Hits/Song.flac", true, file => file.Tags = new MediaFileTags
        {
            Artist = "A",
            Album = "Hits",
            IsCompilation = true,
        });
        MediaFile unflagged = Audio("Hits/Song.mp3", false, file => file.Tags = new MediaFileTags
        {
            Artist = "A",
            Album = "Hits",
        });
        Dictionary<string, FileChoices> choices = [];
        if (selectLossy)
        {
            choices["SONG"] = new FileChoices(unflagged.Id);
        }

        ProcessedTrack track = FolderProcessor.Process("Hits", [flagged, unflagged], choices).Tracks.Single();

        track.Album!.AlbumArtist.Should().Be(expectedArtist);
        track.Metadata.IsCompilation.Should().Be(!selectLossy);
    }

    [Test]
    public void Process_TrackCovers_PictureFilesFirstThenEmbeddedPictures()
    {
        MediaFile primary = Audio("A/Song.flac", true, file => Embedded(file, 500));
        MediaFile secondary = Audio("A/Song.mp3", false, file => Embedded(file, 600));
        MediaFile video = TestFiles.Create("A/Song.mkv", configure: file => Embedded(file, 700));
        MediaFile small = TestFiles.Create("A/Song.jpg", configure: file => (file.Width, file.Height) = (100, 100));
        MediaFile large = TestFiles.Create("A/song.png", configure: file => (file.Width, file.Height) = (300, 300));

        ProcessedTrack track = FolderProcessor.Process("A", [primary, secondary, video, small, large]).Tracks.Single();

        track.Covers.Select(cover => (cover.File, cover.Source)).Should().Equal(
            (large, CoverSource.File),
            (small, CoverSource.File),
            (primary, CoverSource.Embedded),
            (secondary, CoverSource.Embedded),
            (video, CoverSource.Embedded));
        track.Covers[0].MimeType.Should().Be("image/png");
        track.Covers[2].Width.Should().Be(500);
    }

    [Test]
    public void Process_SelectedFiles_WinOverTheQualityRule()
    {
        MediaFile flac = Audio("A/Song.flac", true, file => file.Tags = new MediaFileTags { Title = "Lossless" });
        MediaFile mp3 = Audio("A/Song.mp3", false, file =>
        {
            file.Tags = new MediaFileTags { Title = "Lossy" };
            file.Duration = TimeSpan.FromSeconds(5);
            Embedded(file, 600);
        });
        MediaFile small = TestFiles.Create("A/Song.mp4", configure: file => (file.Width, file.Height) = (320, 240));
        MediaFile large = TestFiles.Create("A/Song.mkv", configure: file => (file.Width, file.Height) = (640, 480));
        MediaFile picture = TestFiles.Create("A/Song.jpg", configure: file => (file.Width, file.Height) = (300, 300));
        Dictionary<string, FileChoices> choices = new() { ["SONG"] = new FileChoices(mp3.Id, small.Id) };

        ProcessedTrack track = FolderProcessor.Process("A", [flac, mp3, small, large, picture], choices)
            .Tracks.Single();

        track.PrimaryAudio.Should().BeSameAs(mp3);
        track.PrimaryVideo.Should().BeSameAs(small);
        track.Metadata.Title.Should().Be("Lossy");
        track.Duration.Should().Be(TimeSpan.FromSeconds(5));
        // The picture file of the song comes before the cover embedded in the selected audio file.
        track.Covers.Select(cover => (cover.File, cover.Source)).Should().Equal(
            (picture, CoverSource.File),
            (mp3, CoverSource.Embedded));
    }

    [Test]
    public void Process_SelectedFilesOutsideTheirCategory_AreIgnored()
    {
        MediaFile flac = Audio("A/Song.flac", true);
        MediaFile mp3 = Audio("A/Song.mp3", false);
        MediaFile video = TestFiles.Create("A/Song.mkv");
        MediaFile picture = TestFiles.Create("A/Song.jpg", configure: file => (file.Width, file.Height) = (300, 300));
        Dictionary<string, FileChoices> choices = new()
        {
            ["SONG"] = new FileChoices(video.Id, mp3.Id),
            ["OTHER"] = new FileChoices(mp3.Id),
        };

        ProcessedTrack track = FolderProcessor.Process("A", [flac, mp3, video, picture], choices).Tracks.Single();

        track.PrimaryAudio.Should().BeSameAs(flac);
        track.PrimaryVideo.Should().BeSameAs(video);
        track.Covers[0].File.Should().BeSameAs(picture);
    }

    [Test]
    public void Process_FileNamesWithoutTags_UseThePatternOfTheFolder()
    {
        MediaFile[] files =
        [
            Audio("X - A.mp3", false),
            Audio("Y - A.mp3", false),
            Audio("Z - A.mp3", false),
        ];

        ProcessedFolder folder = FolderProcessor.Process(string.Empty, files);

        folder.Tracks.Select(track => (track.Metadata.Title, track.Metadata.Artist))
            .Should().Equal(("X", "A"), ("Y", "A"), ("Z", "A"));
    }

    [Test]
    public void AlbumCoverCandidates_CoverNamesAndDiscFolders_AreFoundInTheOrderOfTheNames()
    {
        var album = Guid.NewGuid();
        var single = Guid.NewGuid();
        AlbumFolder[] folders =
        [
            new(album, MediaSource.DefaultId, "Band/Double/CD1"),
            new(album, MediaSource.DefaultId, "Band/Double/CD2"),
            new(single, MediaSource.DefaultId, "Band/Single"),
        ];
        AlbumCoverImage folderJpg = Image("Band/Single/folder.jpg", 500);
        AlbumCoverImage coverJpg = Image("Band/Single/cover.jpg", 100);
        AlbumCoverImage parent = Image("Band/Double/cover.png", 300);
        AlbumCoverImage other = Image("Band/Other/cover.jpg", 300);

        IReadOnlyDictionary<Guid, IReadOnlyList<AlbumCoverImage>> covers = AlbumCoverCandidates.Select(
            folders,
            [folderJpg, coverJpg, parent, other],
            ["cover", "folder"]);

        covers[single].Should().Equal(coverJpg, folderJpg);
        covers[album].Should().Equal(parent);
    }

    [TestCase("Album/CD1", "Album")]
    [TestCase("CD2", "")]
    [TestCase("Album", null)]
    public void ParentOfDiscFolder_Folder_IsTheFolderAboveDiscFolders(string directory, string? expected)
    {
        AlbumCoverCandidates.ParentOfDiscFolder(directory).Should().Be(expected);
    }

    private static void Protect(MediaFile file)
    {
        file.Issue = MediaFileIssue.Protected;
    }

    private static MediaFile Audio(string path, bool lossless, Action<MediaFile>? configure = null)
    {
        return TestFiles.Create(path, MediaFileKind.Audio, file =>
        {
            file.IsLossless = lossless;
            file.Duration = TimeSpan.FromSeconds(3);
            configure?.Invoke(file);
        });
    }

    private static void Embedded(MediaFile file, int size)
    {
        file.HasEmbeddedPicture = true;
        file.EmbeddedPictureWidth = size;
        file.EmbeddedPictureHeight = size;
        file.EmbeddedPictureMimeType = "image/jpeg";
    }

    private static AlbumCoverImage Image(string path, int size)
    {
        int slash = path.LastIndexOf('/');
        string name = path[(slash + 1)..];
        return new AlbumCoverImage(
            Guid.NewGuid(),
            MediaSource.DefaultId,
            path,
            path[..slash],
            FileGrouper.NormalizeBaseName(name[..name.LastIndexOf('.')]),
            name[(name.LastIndexOf('.') + 1)..],
            1000,
            size,
            size);
    }
}
