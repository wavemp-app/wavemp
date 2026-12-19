using AwesomeAssertions;
using WaveMP.Core.Trash.Deletions;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Trash.Tests.Deletions;

/// <summary>
/// Which files a deletion removes and whether the song goes with them: a song keeps its data while an audio or a
/// video file is left.
/// </summary>
[TestFixture]
public class TrackDeletionPlansTests
{
    private static readonly TrackDeletionFile _flac = new(Guid.NewGuid(), "Band/Song.flac", MediaFileKind.Audio, 30);
    private static readonly TrackDeletionFile _mp3 = new(Guid.NewGuid(), "Band/Song.mp3", MediaFileKind.Audio, 10);
    private static readonly TrackDeletionFile _video = new(Guid.NewGuid(), "Band/Song.mkv", MediaFileKind.Video, 50);
    private static readonly TrackDeletionFile _cover = new(Guid.NewGuid(), "Band/Song.jpg", MediaFileKind.Image, 4);
    private static readonly TrackDeletionFile _lyrics = new(Guid.NewGuid(), "Band/Song.lrc", MediaFileKind.Lyrics, 1);

    [Test]
    public void Plan_WithoutFiles_DeletesTheWholeSongWithItsData()
    {
        TrackDeletionTarget target = Target(_flac, _cover, _lyrics);

        TrackDeletionPreview preview = TrackDeletionPlans.Plan(target, null)!;

        preview.Should().BeEquivalentTo(new
        {
            target.TrackId,
            DeletesSong = true,
            Files = new[] { _flac, _cover, _lyrics },
            RemainingFiles = 0,
            Plays = 7,
            Ratings = 2,
            PlaylistEntries = 3,
            Favorites = 1,
        });
        preview.TotalSize.Should().Be(35);
        TrackDeletionPlans.Plan(target, []).Should().BeEquivalentTo(preview);
    }

    [Test]
    public void Plan_OneOfTwoAudioFiles_KeepsTheSongAndItsData()
    {
        TrackDeletionPreview preview = TrackDeletionPlans.Plan(Target(_flac, _mp3, _cover), [_mp3.Id])!;

        preview.Should().BeEquivalentTo(new
        {
            DeletesSong = false,
            Files = new[] { _mp3 },
            RemainingFiles = 2,
            Plays = 0,
            Ratings = 0,
            PlaylistEntries = 0,
            Favorites = 0,
        });
        preview.TotalSize.Should().Be(10);
    }

    [Test]
    public void Plan_TheOnlyAudioFileOfASongWithVideo_KeepsTheSong()
    {
        TrackDeletionPreview preview = TrackDeletionPlans.Plan(Target(_flac, _video), [_flac.Id])!;

        (preview.DeletesSong, preview.RemainingFiles).Should().Be((false, 1));
        preview.Files.Should().Equal(_flac);
    }

    [Test]
    public void Plan_TheLastAudioAndVideoFiles_DeletesTheWholeSongWithAllItsFiles()
    {
        TrackDeletionPreview preview =
            TrackDeletionPlans.Plan(Target(_flac, _video, _cover, _lyrics), [_flac.Id, _video.Id])!;

        preview.DeletesSong.Should().BeTrue();
        preview.Files.Should().Equal(_flac, _video, _cover, _lyrics);
        (preview.Plays, preview.Ratings, preview.PlaylistEntries, preview.Favorites).Should().Be((7, 2, 3, 1));
    }

    [Test]
    public void Plan_OnlyPicturesAndLyrics_KeepsTheSong()
    {
        TrackDeletionPreview preview = TrackDeletionPlans.Plan(
            Target(_mp3, _cover, _lyrics),
            [_cover.Id, _lyrics.Id, _cover.Id])!;

        preview.DeletesSong.Should().BeFalse();
        preview.Files.Should().Equal(_cover, _lyrics);
        preview.RemainingFiles.Should().Be(1);
    }

    [Test]
    public void Plan_AFileOfAnotherSong_IsRefused()
    {
        TrackDeletionPlans.Plan(Target(_flac, _cover), [_flac.Id, _video.Id]).Should().BeNull();
    }

    private static TrackDeletionTarget Target(params TrackDeletionFile[] files)
    {
        return new TrackDeletionTarget(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Band",
            files,
            Plays: 7,
            Ratings: 2,
            PlaylistEntries: 3,
            Favorites: 1);
    }
}
