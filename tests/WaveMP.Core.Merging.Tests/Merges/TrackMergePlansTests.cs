using AwesomeAssertions;
using WaveMP.Core.Merging.Merges;
using WaveMP.Core.Merging.Tests.Fakes;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Tests.Merges;

/// <summary>
/// The plan of a merge: audio and video with different file names become one song with the name of the video, and of
/// duplicates of the same kind the best file stays while the others go into the trash.
/// </summary>
[TestFixture]
public class TrackMergePlansTests
{
    [Test]
    public void Plan_AudioAndVideo_RenamesTheAudioFileAndItsCompanionsToTheVideo()
    {
        TrackMergeSong audio = Songs.Song(
            "Band/Album",
            "01 Song",
            [
                Songs.File("Band/Album/01 Song.mp3", MediaFileKind.Audio, 320_000),
                Songs.File("Band/Album/01 Song.jpg", MediaFileKind.Image),
                Songs.File("Band/Album/01 Song.lrc", MediaFileKind.Lyrics),
            ],
            plays: 4,
            ratings: 1,
            playlistEntries: 2,
            favorites: 1);
        TrackMergeSong video = Songs.Song(
            "Band/Videos",
            "Song (Official Video)",
            [Songs.File("Band/Videos/Song (Official Video).MKV", MediaFileKind.Video, 4_000_000)]);

        TrackMergeResult result = TrackMergePlans.Plan([audio, video], new TrackMergeRequest([audio.TrackId]));

        result.Status.Should().Be(TrackMergeStatus.Done);
        TrackMergePreview preview = result.Preview!;
        (preview.TrackId, preview.Kind, preview.DirectoryPath, preview.BaseName).Should().Be((
            video.TrackId,
            TrackMergeKind.AudioAndVideo,
            "Band/Videos",
            "Song (Official Video)"));
        preview.Songs.Select(song => song.TrackId).Should().Equal(video.TrackId, audio.TrackId);
        preview.Files.Select(file => (file.File.RelativePath, file.Action, file.NewRelativePath)).Should().Equal(
            ("Band/Videos/Song (Official Video).MKV", TrackMergeFileAction.Keep,
                "Band/Videos/Song (Official Video).MKV"),
            ("Band/Album/01 Song.jpg", TrackMergeFileAction.Move, "Band/Videos/Song (Official Video).jpg"),
            ("Band/Album/01 Song.lrc", TrackMergeFileAction.Move, "Band/Videos/Song (Official Video).lrc"),
            ("Band/Album/01 Song.mp3", TrackMergeFileAction.Move, "Band/Videos/Song (Official Video).mp3"));
        (preview.AudioFileId, preview.VideoFileId)
            .Should().Be((audio.FileOf("01 Song.mp3").Id, video.Files[0].Id));
        (preview.MovedPlays, preview.MovedRatings, preview.MovedPlaylistEntries, preview.MovedFavorites)
            .Should().Be((4, 1, 2, 1));
    }

    [Test]
    public void Plan_DuplicatesOfTheSameKind_KeepsTheBestFileAndTrashesTheOthers()
    {
        TrackMergeSong low = Songs.Song(
            "Band/Old",
            "Song",
            [
                Songs.File("Band/Old/Song.mp3", MediaFileKind.Audio, 128_000),
                Songs.File("Band/Old/Song.jpg", MediaFileKind.Image),
            ],
            plays: 7);
        TrackMergeSong high = Songs.Song(
            "Band/New",
            "Song",
            [
                Songs.File("Band/New/Song.flac", MediaFileKind.Audio, 900_000),
                Songs.File("Band/New/Song.jpg", MediaFileKind.Image),
            ]);

        TrackMergePreview preview = TrackMergePlans.Plan([low, high], new TrackMergeRequest([])).Preview!;

        (preview.TrackId, preview.Kind).Should().Be((high.TrackId, TrackMergeKind.SameKind));
        preview.ProposedAudioFileId.Should().Be(high.FileOf("Song.flac").Id);
        preview.Files.Select(file => (file.File.RelativePath, file.Action)).Should().Equal(
            ("Band/New/Song.flac", TrackMergeFileAction.Keep),
            ("Band/New/Song.jpg", TrackMergeFileAction.Keep),
            ("Band/Old/Song.jpg", TrackMergeFileAction.Trash),
            ("Band/Old/Song.mp3", TrackMergeFileAction.Trash));
        preview.MovedPlays.Should().Be(7);
    }

    [Test]
    public void Plan_AudioFileChosenByTheAdmin_KeepsItInsteadOfTheBest()
    {
        TrackMergeSong low = Songs.Song("Old", "Song", [Songs.File("Old/Song.mp3", MediaFileKind.Audio, 128_000)]);
        TrackMergeSong high = Songs.Song("New", "Track", [Songs.File("New/Track.ogg", MediaFileKind.Audio, 500_000)]);

        TrackMergePreview preview = TrackMergePlans
            .Plan([high, low], new TrackMergeRequest([], AudioFileId: low.Files[0].Id))
            .Preview!;

        (preview.TrackId, preview.AudioFileId, preview.ProposedAudioFileId)
            .Should().Be((low.TrackId, low.Files[0].Id, high.Files[0].Id));
        preview.Files.Single(file => file.File == high.Files[0]).Action.Should().Be(TrackMergeFileAction.Trash);
    }

    [Test]
    public void Plan_PictureOfTheSameNameAsOneOfTheSongThatStays_GoesIntoTheTrash()
    {
        TrackMergeSong audio = Songs.Song(
            "A",
            "Song",
            [
                Songs.File("A/Song.mp3", MediaFileKind.Audio, 320_000),
                Songs.File("A/Song.jpg", MediaFileKind.Image),
                Songs.File("A/Song.png", MediaFileKind.Image),
            ]);
        TrackMergeSong video = Songs.Song(
            "B",
            "Clip",
            [
                Songs.File("B/Clip.mp4", MediaFileKind.Video, 2_000_000),
                Songs.File("B/clip.JPG", MediaFileKind.Image),
            ]);

        TrackMergePreview preview = TrackMergePlans.Plan([audio, video], new TrackMergeRequest([])).Preview!;

        preview.Files.Select(file => (file.File.RelativePath, file.Action, file.NewRelativePath)).Should().Equal(
            ("B/Clip.mp4", TrackMergeFileAction.Keep, "B/Clip.mp4"),
            ("B/clip.JPG", TrackMergeFileAction.Keep, "B/clip.JPG"),
            ("A/Song.jpg", TrackMergeFileAction.Trash, null),
            ("A/Song.mp3", TrackMergeFileAction.Move, "B/Clip.mp3"),
            ("A/Song.png", TrackMergeFileAction.Move, "B/Clip.png"));
    }

    [Test]
    public void Rank_FilesOfOneKind_SortsByResolutionBitrateLengthAndTags()
    {
        TrackMergeSong song = Songs.Song(
            "A",
            "Song",
            [
                Songs.File("A/a.mp3", MediaFileKind.Audio, 320_000, seconds: 170),
                Songs.File("A/b.mp3", MediaFileKind.Audio, 320_000, seconds: 180, tags: 2),
                Songs.File("A/c.mp3", MediaFileKind.Audio, 320_000, seconds: 180, tags: 6),
                Songs.File("A/d.mp3", MediaFileKind.Audio, 128_000, seconds: 200),
                Songs.File("A/hd.mp4", MediaFileKind.Video, 1_000_000, width: 1920, height: 1080),
                Songs.File("A/sd.mp4", MediaFileKind.Video, 3_000_000, width: 640, height: 360),
            ]);

        TrackMergePlans.Rank(song.Files.Where(file => file.Kind == MediaFileKind.Audio))
            .Select(file => file.FileName).Should().Equal("c.mp3", "b.mp3", "a.mp3", "d.mp3");
        TrackMergePlans.Rank(song.Files.Where(file => file.Kind == MediaFileKind.Video))
            .Select(file => file.FileName).Should().Equal("hd.mp4", "sd.mp4");
    }

    [Test]
    public void Plan_ChosenFileOfAnotherKind_ReturnsFileNotFound()
    {
        TrackMergeSong first = Songs.Song("A", "One", [Songs.File("A/One.mp3", MediaFileKind.Audio)]);
        TrackMergeSong second = Songs.Song("A", "Two", [Songs.File("A/Two.mp4", MediaFileKind.Video)]);

        TrackMergePlans.Plan([first, second], new TrackMergeRequest([], VideoFileId: first.Files[0].Id))
            .Status.Should().Be(TrackMergeStatus.FileNotFound);
    }

    [Test]
    public void Plan_SongsOfDifferentSources_ReturnsSourcesDiffer()
    {
        TrackMergeSong first = Songs.Song("A", "One", [Songs.File("A/One.mp3", MediaFileKind.Audio)]);
        TrackMergeSong second = Songs.Song(
            "A",
            "Two",
            [Songs.File("A/Two.mp4", MediaFileKind.Video)],
            sourceId: Guid.NewGuid());

        TrackMergePlans.Plan([first, second], new TrackMergeRequest([]))
            .Status.Should().Be(TrackMergeStatus.SourcesDiffer);
    }

    [Test]
    public void Plan_OneSong_ReturnsInvalid()
    {
        TrackMergeSong song = Songs.Song("A", "One", [Songs.File("A/One.mp3", MediaFileKind.Audio)]);

        TrackMergePlans.Plan([song], new TrackMergeRequest([])).Status.Should().Be(TrackMergeStatus.Invalid);
    }
}
