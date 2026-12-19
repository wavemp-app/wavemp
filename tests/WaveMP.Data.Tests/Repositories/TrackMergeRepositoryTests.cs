using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Seeds;

namespace WaveMP.Data.Tests.Repositories;

/// <summary>
/// What merging songs and splitting a song write: the moved files, the data of the profiles and every other reference
/// of the songs that go, which moves to the song that stays by id, and the new song of a split with its pair "not the
/// same song".
/// </summary>
[TestFixture]
[Category("Integration")]
public class TrackMergeRepositoryTests : LibraryDatabaseTests
{
    protected override string DatabaseName => "wavemp_tests_data_track_merges";

    [Test]
    public async Task GetSongsAsync_Songs_ReturnsThemInTheOrderAskedWithFilesAndCounts()
    {
        Library library = await SeedAsync();

        IReadOnlyList<TrackMergeSong> songs =
            await CreateRepository().GetSongsAsync([library.Video.Id, library.Audio.Id, Guid.NewGuid()]);

        songs.Select(song => song.TrackId).Should().Equal(library.Video.Id, library.Audio.Id);
        TrackMergeSong audio = songs[1];
        (audio.Title, audio.ArtistName, audio.DirectoryPath).Should().Be(("Song", "Band", "Old"));
        audio.Files.Select(file => (file.RelativePath, file.Kind)).Should().Equal(
            ("Old/Song.jpg", MediaFileKind.Image),
            ("Old/Song.lrc", MediaFileKind.Lyrics),
            ("Old/Song.mp3", MediaFileKind.Audio));
        audio.Files[2].TagCount.Should().Be(2);
        (audio.Plays, audio.Ratings, audio.PlaylistEntries, audio.Favorites).Should().Be((2, 2, 1, 1));
    }

    [Test]
    public async Task IsBaseNameTakenAsync_NameOfAFileOrSongOfTheFolder_IsTakenWithoutRegardToCase()
    {
        await SeedAsync();
        TrackMergeRepository repository = CreateRepository();

        (await repository.IsBaseNameTakenAsync(MediaSource.DefaultId, "Old", "song")).Should().BeTrue();
        (await repository.IsBaseNameTakenAsync(MediaSource.DefaultId, "Old", "Song (Video)")).Should().BeFalse();
        (await repository.IsBaseNameTakenAsync(MediaSource.DefaultId, "New", "Song")).Should().BeFalse();
    }

    [Test]
    public async Task MergeAsync_AudioIntoVideo_MovesFilesAndAllReferencesToTheSongThatStays()
    {
        Library library = await SeedAsync();
        Guid other = await SeedOtherAsync();
        await SeedReferencesAsync(library, other);

        await CreateRepository().MergeAsync(new TrackMergeChanges(
            library.Video.Id,
            [library.Audio.Id],
            [
                new TrackFileRename(library.Mp3.Id, "New/Clip.mp3"),
                new TrackFileRename(library.Picture.Id, "New/Clip.jpg"),
                new TrackFileRename(library.Lyrics.Id, "New/Clip.lrc"),
            ],
            [],
            library.Audio.Id,
            library.Video.Id,
            [ReplacedFilesMove.ForSong(MediaSource.DefaultId, "Old", "Song", MediaSource.DefaultId, "New", "Clip")]));

        await using WaveMpDbContext dbContext = CreateDbContext();
        Guid video = library.Video.Id;
        Guid audio = library.Audio.Id;
        (await dbContext.Tracks.AnyAsync(track => track.Id == audio)).Should().BeFalse();
        Track merged = await dbContext.Tracks.SingleAsync(track => track.Id == video);
        merged.FirstSeenAt.Should().Be(LibrarySeed.DefaultTime);
        (merged.AudioSongStartMilliseconds, merged.VideoSongStartMilliseconds).Should().Be((1500, 250));
        merged.CoverPriority.Should().Be(CoverPriority.TrackOnly);
        (await dbContext.MediaFiles
                .Where(file => file.TrackId == video)
                .Select(file => file.RelativePath)
                .ToListAsync())
            .Should().BeEquivalentTo("New/Clip.mkv", "New/Clip.mp3", "New/Clip.jpg", "New/Clip.lrc");
        MediaFile mp3 = await dbContext.MediaFiles.SingleAsync(file => file.Id == library.Mp3.Id);
        (mp3.DirectoryPath, mp3.FileName, mp3.BaseName, mp3.NormalizedBaseName)
            .Should().Be(("New", "Clip.mp3", "Clip", "CLIP"));

        (await dbContext.PlayHistory.CountAsync(play => play.TrackId == video)).Should().Be(3);
        (await dbContext.PlaylistEntries.CountAsync(entry => entry.TrackId == video)).Should().Be(1);
        (await dbContext.TrackSkips.CountAsync(skip => skip.TrackId == video)).Should().Be(1);
        (await dbContext.TrackRatings.Where(rating => rating.TrackId == video).Select(rating => rating.Rating)
            .ToListAsync()).Should().BeEquivalentTo([2, 4], "the rating of the song that stays wins");
        (await dbContext.Favorites.CountAsync(favorite => favorite.TrackId == video)).Should().Be(1);
        (await dbContext.TrackDislikes.CountAsync(dislike => dislike.TrackId == video)).Should().Be(1);
        (await dbContext.LyricsDownloads.SingleAsync(download => download.TrackId == video)).Content
            .Should().Be("[00:01.00]Hello");
        (await dbContext.OnlineCovers.CountAsync(cover => cover.TrackId == video)).Should().Be(1);
        (await dbContext.OwnAlbumTracks.CountAsync(row => row.TrackId == video)).Should().Be(1);
        ImportItem import = await dbContext.ImportItems.SingleAsync();
        (import.TrackId, import.DuplicateTrackId).Should().Be(((Guid?)video, (Guid?)null));
        PlaybackState state = await dbContext.PlaybackStates.SingleAsync();
        state.TrackIds.Should().Equal(video, other, video);
        state.RadioSeedId.Should().Be(video);
        TrackDistinction distinction = await dbContext.TrackDistinctions.SingleAsync();
        (distinction.FirstTrackId, distinction.SecondTrackId).Should().Be(TrackDistinction.Order(video, other));
        (await dbContext.ReplacedLyricsFiles.SingleAsync()).Should().BeEquivalentTo(
            new { DirectoryPath = "New", FileName = "Clip.lrc" });
        (await dbContext.LibraryIssues.CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task MergeAsync_DuplicatesOfTheSameKind_RemovesTheTrashedFileAndKeepsReferences()
    {
        LibrarySeed seed = new();
        Artist band = seed.Artist("Band");
        Track first = seed.Track("Twin", band, duration: TimeSpan.FromMinutes(3));
        Track second = seed.Track("Twin", band, duration: TimeSpan.FromMinutes(3));
        seed.File($"{first.BaseName}.mp3", MediaFileKind.Audio, first);
        MediaFile better = seed.File($"{second.BaseName}.flac", MediaFileKind.Audio, second);
        MediaFile worse = seed.File($"{second.BaseName}.mp3", MediaFileKind.Audio, second, isPrimary: false);
        User user = seed.User();
        seed.Play(user, first, LibrarySeed.DefaultTime);
        seed.Favorite(user, first);
        await SaveAsync(seed);

        await CreateRepository().MergeAsync(new TrackMergeChanges(
            second.Id,
            [first.Id],
            [],
            [worse.Id, (await FileOfAsync(first.Id)).Id],
            second.Id,
            null,
            []));

        await using WaveMpDbContext dbContext = CreateDbContext();
        (await dbContext.Tracks.Select(track => track.Id).ToListAsync()).Should().Equal(second.Id);
        (await dbContext.MediaFiles.Select(file => file.Id).ToListAsync()).Should().Equal(better.Id);
        (await dbContext.PlayHistory.SingleAsync()).TrackId.Should().Be(second.Id);
        (await dbContext.Favorites.SingleAsync()).TrackId.Should().Be(second.Id);
    }

    [Test]
    public async Task MergeAsync_FavoriteWhereTheSongThatStaysIsDisliked_KeepsTheThumbsDown()
    {
        LibrarySeed seed = new();
        Track stays = seed.Track("Stays");
        Track goes = seed.Track("Goes");
        User user = seed.User();
        seed.Dislike(user, stays);
        seed.Favorite(user, goes);
        await SaveAsync(seed);

        await CreateRepository().MergeAsync(new TrackMergeChanges(stays.Id, [goes.Id], [], [], null, null, []));

        await using WaveMpDbContext dbContext = CreateDbContext();
        (await dbContext.Favorites.CountAsync()).Should().Be(0);
        (await dbContext.TrackDislikes.SingleAsync()).TrackId.Should().Be(stays.Id);
    }

    [Test]
    public async Task SplitAsync_Video_MakesANewSongWithTheRenamedFileAndRemembersThePair()
    {
        Library library = await SeedAsync();
        await using (WaveMpDbContext seedContext = CreateDbContext())
        {
            seedContext.TrackFileSelections.Add(new TrackFileSelection
            {
                TrackId = library.Video.Id,
                Category = FileSelectionCategory.Video,
                MediaFileId = library.Mkv.Id,
                RelativePath = library.Mkv.RelativePath,
                IsMissing = false,
                SelectedAt = LibrarySeed.DefaultTime,
            });
            await seedContext.SaveChangesAsync();
        }

        var newTrackId = Guid.CreateVersion7();
        DateTimeOffset now = LibrarySeed.DefaultTime.AddDays(10);

        await CreateRepository().SplitAsync(new TrackSplitChanges(
            library.Video.Id,
            newTrackId,
            "Clip (Video)",
            [new TrackFileRename(library.Mkv.Id, "New/Clip (Video).mkv")],
            now));

        await using WaveMpDbContext dbContext = CreateDbContext();
        Track created = await dbContext.Tracks.SingleAsync(track => track.Id == newTrackId);
        (created.DirectoryPath, created.BaseName, created.NormalizedBaseName, created.HasVideo, created.HasAudio)
            .Should().Be(("New", "Clip (Video)", "CLIP (VIDEO)", true, false));
        (created.FirstSeenAt, created.ReviewedAt).Should().Be((now, (DateTimeOffset?)null));
        MediaFile mkv = await dbContext.MediaFiles.SingleAsync(file => file.Id == library.Mkv.Id);
        (mkv.TrackId, mkv.RelativePath).Should().Be((newTrackId, "New/Clip (Video).mkv"));
        (await dbContext.TrackFileSelections.CountAsync()).Should().Be(0);
        TrackDistinction pair = await dbContext.TrackDistinctions.SingleAsync();
        (pair.FirstTrackId, pair.SecondTrackId).Should().Be(TrackDistinction.Order(library.Video.Id, newTrackId));
        pair.Origin.Should().Be(TrackDistinctionOrigin.Split);
        (await dbContext.TrackRatings.CountAsync(rating => rating.TrackId == library.Video.Id)).Should().Be(1);
    }

    private TrackMergeRepository CreateRepository()
    {
        return new TrackMergeRepository(CreateDbContext());
    }

    private async Task<MediaFile> FileOfAsync(Guid trackId)
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        return await dbContext.MediaFiles.FirstAsync(file => file.TrackId == trackId);
    }

    /// <summary>
    /// An old audio song with picture and lyrics ("Old/Song") and a later video of it ("New/Clip"), with plays,
    /// ratings, a favorite and a playlist entry.
    /// </summary>
    private async Task<Library> SeedAsync()
    {
        LibrarySeed seed = new();
        Artist band = seed.Artist("Band");
        Track audio = seed.Track("Song", band, duration: TimeSpan.FromMinutes(3));
        Track video = seed.Track(
            "Song",
            band,
            duration: TimeSpan.FromMinutes(3),
            hasAudio: false,
            hasVideo: true,
            firstSeenAt: LibrarySeed.DefaultTime.AddDays(5));
        Place(audio, "Old", "Song");
        Place(video, "New", "Clip");
        audio.AudioSongStartMilliseconds = 1500;
        audio.CoverPriority = CoverPriority.TrackOnly;
        video.VideoSongStartMilliseconds = 250;
        MediaFile mp3 = seed.File("Old/Song.mp3", MediaFileKind.Audio, audio);
        mp3.Tags.Title = "Song";
        mp3.Tags.Artist = "Band";
        MediaFile picture = seed.File("Old/Song.jpg", MediaFileKind.Image, audio, isPrimary: false);
        MediaFile lyrics = seed.File("Old/Song.lrc", MediaFileKind.Lyrics, audio, isPrimary: false);
        MediaFile mkv = seed.File("New/Clip.mkv", MediaFileKind.Video, video);
        User first = seed.User();
        User second = seed.User();
        seed.Play(first, audio, LibrarySeed.DefaultTime);
        seed.Play(second, audio, LibrarySeed.DefaultTime.AddHours(1));
        seed.Play(first, video, LibrarySeed.DefaultTime.AddHours(2));
        seed.Rating(first, audio, 5);
        seed.Rating(second, audio, 4);
        seed.Rating(first, video, 2);
        seed.Favorite(second, audio);
        seed.Playlist(first, "Mix", audio);
        await SaveAsync(seed);
        return new Library(audio, video, mp3, picture, lyrics, mkv, first, second);
    }

    private static void Place(Track track, string directoryPath, string baseName)
    {
        track.DirectoryPath = directoryPath;
        track.BaseName = baseName;
        track.NormalizedBaseName = baseName.ToUpperInvariant();
    }

    private async Task<Guid> SeedOtherAsync()
    {
        LibrarySeed seed = new();
        Track other = seed.Track("Other");
        await SaveAsync(seed);
        return other.Id;
    }

    /// <summary>
    /// Every other kind of reference to the audio song: a skip, thumbs down, lyrics found online, an online cover, an
    /// own album, an import, a queue and track radio, a pair "not the same song", a replaced lyrics file and a problem
    /// of the library check.
    /// </summary>
    private async Task SeedReferencesAsync(Library library, Guid other)
    {
        LibrarySeed seed = new();
        User third = seed.User();
        await SaveAsync(seed);
        Guid audio = library.Audio.Id;
        DateTimeOffset time = LibrarySeed.DefaultTime;
        await using WaveMpDbContext dbContext = CreateDbContext();
        dbContext.TrackSkips.Add(new TrackSkip { UserId = library.First.Id, TrackId = audio, SkippedAt = time });
        dbContext.TrackDislikes.Add(new TrackDislike { UserId = third.Id, TrackId = audio, CreatedAt = time });
        dbContext.LyricsDownloads.Add(new LyricsDownload
        {
            TrackId = audio,
            Status = LyricsDownloadStatus.SavedToDatabase,
            Content = "[00:01.00]Hello",
            CheckedAt = time,
        });
        dbContext.OnlineCovers.Add(new OnlineCover
        {
            Id = Guid.CreateVersion7(),
            TrackId = audio,
            FileName = "cover.jpg",
            MimeType = "image/jpeg",
            Size = 10,
            CreatedAt = time,
        });
        OwnAlbum album = new()
        {
            Id = Guid.CreateVersion7(),
            Title = "Own",
            NormalizedTitle = "own",
            AlbumArtist = "Band",
            CreatedAt = time,
            UpdatedAt = time,
        };
        dbContext.OwnAlbums.Add(album);
        dbContext.OwnAlbumTracks.Add(new OwnAlbumTrack
        {
            OwnAlbumId = album.Id,
            TrackId = audio,
            Position = 0,
            State = OwnAlbumTrackState.Member,
            AddedAt = time,
        });
        dbContext.ImportItems.Add(new ImportItem
        {
            Id = Guid.CreateVersion7(),
            Origin = ImportOrigin.Upload,
            FileName = "Song.mp3",
            Kind = MediaFileKind.Audio,
            Size = 10,
            Status = ImportStatus.Imported,
            TrackId = audio,
            DuplicateTrackId = library.Video.Id,
            CreatedAt = time,
            UpdatedAt = time,
        });
        dbContext.PlaybackStates.Add(new PlaybackState
        {
            UserId = library.First.Id,
            TrackIds = [audio, other, library.Video.Id],
            CurrentIndex = 0,
            PositionMilliseconds = 0,
            Shuffle = false,
            Repeat = RepeatMode.Off,
            RadioKind = PlaybackRadioKind.Track,
            RadioSeedId = audio,
            DeviceId = "device",
            DeviceName = "Device",
            ChangedAt = time,
        });
        (Guid first, Guid second) = TrackDistinction.Order(audio, other);
        dbContext.TrackDistinctions.Add(new TrackDistinction
        {
            FirstTrackId = first,
            SecondTrackId = second,
            Origin = TrackDistinctionOrigin.Dismissed,
            CreatedAt = time,
        });
        dbContext.ReplacedLyricsFiles.Add(new ReplacedLyricsFile
        {
            Id = Guid.CreateVersion7(),
            SourceId = MediaSource.DefaultId,
            DirectoryPath = "Old",
            FileName = "Song.lrc",
            CopyPath = "copy/Song.lrc",
            Size = 10,
            Sha256 = new string('0', 64),
            ReplacedAt = time,
        });
        dbContext.LibraryIssues.Add(new LibraryIssue
        {
            Id = Guid.CreateVersion7(),
            Type = LibraryIssueType.PossibleDuplicate,
            TrackId = library.Video.Id,
            RelatedTrackId = audio,
            DetectedAt = time,
        });
        await dbContext.SaveChangesAsync();
    }

    private sealed record Library(
        Track Audio,
        Track Video,
        MediaFile Mp3,
        MediaFile Picture,
        MediaFile Lyrics,
        MediaFile Mkv,
        User First,
        User Second);
}
