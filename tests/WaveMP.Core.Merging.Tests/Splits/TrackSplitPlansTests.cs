using AwesomeAssertions;
using WaveMP.Core.Merging.Splits;
using WaveMP.Core.Merging.Tests.Fakes;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Tests.Splits;

/// <summary>
/// The plan of a split: the chosen files get a new base name in the folder of the song, each song keeps an audio file
/// or a video, and the proposed name says what was split off.
/// </summary>
[TestFixture]
public class TrackSplitPlansTests
{
    private TrackMergeSong _song = null!;

    [SetUp]
    public void SetUp()
    {
        _song = Songs.Song(
            "Band/Album",
            "Song",
            [
                Songs.File("Band/Album/Song.flac", MediaFileKind.Audio),
                Songs.File("Band/Album/Song.mp3", MediaFileKind.Audio),
                Songs.File("Band/Album/Song.mkv", MediaFileKind.Video),
                Songs.File("Band/Album/Song.jpg", MediaFileKind.Image),
                Songs.File("Band/Album/Song.lrc", MediaFileKind.Lyrics),
            ]);
    }

    [Test]
    public void Candidates_Video_ProposesTheNameWithVideoThenWithNumbers()
    {
        TrackSplitPlans.Candidates(_song, [_song.FileOf("Song.mkv").Id]).Take(3)
            .Should().Equal("Song (Video)", "Song (Video 2)", "Song (Video 3)");
    }

    [Test]
    public void Candidates_OneOfSeveralAudioFiles_ProposesTheNameWithAudio()
    {
        TrackSplitPlans.Candidates(_song, [_song.FileOf("Song.mp3").Id]).First().Should().Be("Song (Audio)");
    }

    [Test]
    public void Candidates_AudioAndVideo_ProposesANumber()
    {
        TrackSplitPlans.Candidates(_song, [_song.FileOf("Song.mp3").Id, _song.FileOf("Song.mkv").Id]).Take(2)
            .Should().Equal("Song (2)", "Song (3)");
    }

    [Test]
    public void Check_FilesOfBothSides_IsFine()
    {
        TrackSplitPlans.Check(_song, [_song.FileOf("Song.mkv").Id, _song.FileOf("Song.jpg").Id]).Should().BeNull();
        TrackSplitPlans.Check(_song, []).Should().BeNull();
    }

    [Test]
    public void Check_OnlyAPicture_NeedsMedia()
    {
        TrackSplitPlans.Check(_song, [_song.FileOf("Song.jpg").Id]).Should().Be(TrackSplitStatus.NeedsMedia);
    }

    [Test]
    public void Check_AllAudioFilesAndVideos_NeedsMedia()
    {
        Guid[] all = [.. _song.Files.Where(file => file.Kind != MediaFileKind.Lyrics).Select(file => file.Id)];

        TrackSplitPlans.Check(_song, all).Should().Be(TrackSplitStatus.NeedsMedia);
    }

    [Test]
    public void Check_FileOfAnotherSong_ReturnsFileNotFound()
    {
        TrackSplitPlans.Check(_song, [Guid.NewGuid()]).Should().Be(TrackSplitStatus.FileNotFound);
    }

    [TestCase("Song (Video)", true)]
    [TestCase("song", false)]
    [TestCase("", false)]
    [TestCase("A/B", false)]
    [TestCase(".hidden", false)]
    [TestCase("Trailing.", false)]
    public void IsValidName_Name_IsAValidOtherFileName(string name, bool valid)
    {
        TrackSplitPlans.IsValidName(_song, name, 2000).Should().Be(valid);
    }

    [Test]
    public void IsValidName_PathLongerThanTheScanAllows_IsInvalid()
    {
        TrackSplitPlans.IsValidName(_song, "Song (Video)", 20).Should().BeFalse();
    }

    [Test]
    public void Plan_VideoAndItsPicture_GivesThemTheNewBaseName()
    {
        TrackSplitPreview preview = TrackSplitPlans.Plan(
            _song,
            [_song.FileOf("Song.mkv").Id, _song.FileOf("Song.jpg").Id],
            "Song (Live)",
            "Song (2)");

        preview.Files.Select(file => (file.File.FileName, file.Moves, file.NewRelativePath)).Should().Equal(
            ("Song.flac", false, "Band/Album/Song.flac"),
            ("Song.jpg", true, "Band/Album/Song (Live).jpg"),
            ("Song.lrc", false, "Band/Album/Song.lrc"),
            ("Song.mkv", true, "Band/Album/Song (Live).mkv"),
            ("Song.mp3", false, "Band/Album/Song.mp3"));
        (preview.BaseName, preview.ProposedBaseName).Should().Be(("Song (Live)", "Song (2)"));
    }
}
