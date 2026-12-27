using System.Data.Common;
using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using WaveMP.Core.Jobs.Extensions;
using WaveMP.Core.Jobs.Runs;
using WaveMP.Core.Metadata.Extensions;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Core.Scanning.Extensions;
using WaveMP.Core.Scanning.Plans;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Scanning.Selections;
using WaveMP.Core.Scanning.Writers;
using WaveMP.Core.Settings.Extensions;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Services;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Data.Extensions;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;
using WaveMP.Testing.Seeds;

namespace WaveMP.Core.Scanning.Tests.Scans;

/// <summary>
/// Scans synthetic media created with ffmpeg into a real PostgreSQL database, with TagLib# and ffprobe.
/// </summary>
[TestFixture]
[Category("Integration")]
public class LibraryScannerTests
{
    private const string DatabaseName = "wavemp_tests_scanning_library_scanner";

    private static readonly DateTimeOffset _day = LibrarySeed.DefaultTime;

    private readonly List<Guid> _users = [];

    private TestDatabase _database = null!;
    private TemporaryDirectory _media = null!;
    private ServiceProvider _services = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _database = await TestDatabase.CreateMigratedAsync(DatabaseName);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        await _database.DisposeAsync();
    }

    [SetUp]
    public async Task SetUp()
    {
        await using WaveMpDbContext dbContext = _database.CreateDbContext();
        await dbContext.Database.ExecuteSqlRawAsync(
            "TRUNCATE covers, media_files, tracks, albums, artists RESTART IDENTITY CASCADE");
        await dbContext.MediaSources.Where(source => source.Id != MediaSource.DefaultId).ExecuteDeleteAsync();
        await dbContext.MediaSources
            .Where(source => source.Id == MediaSource.DefaultId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(source => source.Path, (string?)null)
                .SetProperty(source => source.IsActive, true));
        _media = new TemporaryDirectory();
        _services = CreateServices(_media.Path);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        _media.Dispose();

        // The clean-up before each test leaves the profiles alone.
        Guid[] users = [.. _users];
        _users.Clear();
        await using WaveMpDbContext db = _database.CreateDbContext();
        await db.Users.Where(user => users.Contains(user.Id)).ExecuteDeleteAsync();
    }

    [Test]
    public async Task Scan_FilesWithTheSameBaseName_BecomeOneTrack()
    {
        await AudioAsync("Song.mp3");
        await VideoAsync("Song.mkv", 320, 240);
        await ImageAsync("Song.jpg", 100, 100);
        await AudioAsync("Other.MP3");
        await ImageAsync("other.jpg", 50, 50);

        ScanResult result = await ScanAsync();

        result.Statistics.FilesAdded.Should().Be(5);
        result.Statistics.TracksAdded.Should().Be(2);
        await using WaveMpDbContext db = _database.CreateDbContext();
        Track song = await LoadTrackAsync(db, "SONG");
        song.HasAudio.Should().BeTrue();
        song.HasVideo.Should().BeTrue();
        song.Files.Should().HaveCount(3);
        song.Files.Where(file => file.IsPrimary).Select(file => file.Extension).Should().BeEquivalentTo("mp3", "mkv");
        MediaFile video = song.Files.Single(file => file.Kind == MediaFileKind.Video);
        (video.Codec, video.AudioCodec, video.PixelFormat).Should().Be(("mpeg4", "aac", "yuv420p"));
        video.MetadataVersion.Should().Be(ScannerVersions.VideoMetadata);
        MediaFile audio = song.Files.Single(file => file.Kind == MediaFileKind.Audio);
        (audio.AudioCodec, audio.PixelFormat).Should().Be(((string?)null, (string?)null));
        audio.MetadataVersion.Should().Be(ScannerVersions.AudioMetadata);
        song.Covers.Should().ContainSingle(cover => cover.IsPrimary && cover.Source == CoverSource.File);
        (await LoadTrackAsync(db, "OTHER")).Files.Select(file => file.FileName)
            .Should().BeEquivalentTo("Other.MP3", "other.jpg");
    }

    [Test]
    public async Task Scan_Duplicates_ChoosesTheHighestQualityAndKeepsAllFiles()
    {
        await AudioAsync("Dup.flac", AudioFormat.Flac);
        await AudioAsync("Dup.mp3", AudioFormat.Mp3, bitrate: 320);
        await AudioAsync("Lossy.mp3", AudioFormat.Mp3, bitrate: 320);
        await AudioAsync("Lossy.m4a", AudioFormat.M4a, bitrate: 128);
        await AudioAsync("Hires.flac", AudioFormat.Flac, sampleRate: 96000, bitDepth: 24);
        await AudioAsync("Hires.wav", AudioFormat.Wav);
        await VideoAsync("Clip.mp4", 320, 240);
        await VideoAsync("Clip.mkv", 640, 480);
        await AudioAsync("Art.mp3");
        await ImageAsync("Art.jpg", 100, 100);
        await ImageAsync("Art.png", 300, 300);

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.MediaFiles.CountAsync()).Should().Be(11);
        (await PrimaryAsync(db, "DUP")).Should().Equal("Dup.flac");
        (await PrimaryAsync(db, "LOSSY")).Should().Equal("Lossy.mp3");
        (await PrimaryAsync(db, "HIRES")).Should().Equal("Hires.flac");
        (await PrimaryAsync(db, "CLIP")).Should().Equal("Clip.mkv");
        Track art = await LoadTrackAsync(db, "ART");
        art.Covers.Single(cover => cover.IsPrimary).MediaFile!.FileName.Should().Be("Art.png");
        art.Covers.Should().HaveCount(2);
    }

    [Test]
    public async Task Scan_AlbumFolders_FindTheAlbumCoverByItsFixedNameAlsoAboveDiscFolders()
    {
        Directory.CreateDirectory(_media.Combine("Band/Album"));
        await AudioAsync("Band/Album/01 - One.mp3");
        await AudioAsync("Band/Album/02 - Two.mp3");
        await ImageAsync("Band/Album/folder.jpg", 400, 400);
        await ImageAsync("Band/Album/cover.jpg", 100, 100);
        await AudioAsync("Band/Double/CD1/01 Start.mp3");
        await AudioAsync("Band/Double/CD2/01 End.mp3");
        await ImageAsync("Band/Double/front.png", 300, 300);
        await ImageAsync("Band/Double/cover.png", 200, 200);

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Album album = await LoadAlbumAsync(db, "Album");
        album.Tracks.Should().HaveCount(2);
        album.Covers.OrderByDescending(cover => cover.IsPrimary).Select(cover => cover.MediaFile!.FileName)
            .Should().Equal("cover.jpg");
        Album twoDiscs = await LoadAlbumAsync(db, "Double");
        twoDiscs.Tracks.Select(track => (track.Title, track.DiscNumber))
            .Should().BeEquivalentTo([("Start", 1), ("End", (int?)2)]);
        twoDiscs.Covers.Should().ContainSingle(cover => cover.IsPrimary)
            .Which.MediaFile!.FileName.Should().Be("cover.png");
        twoDiscs.Covers.Should().ContainSingle();
        twoDiscs.AlbumArtist!.Name.Should().Be("Band");
    }

    [Test]
    public async Task Scan_PictureInTheArtistFolder_IsThePictureOfTheArtistButNotOfOthers()
    {
        TestTags band = new() { Artist = "Band", Album = "Album" };
        await AudioAsync("Band/Album/01 - One.mp3", tags: band with { Title = "One" });
        await AudioAsync("Band/Album/02 - Two.mp3", tags: band with { Title = "Two", Artist = "Guest" });
        await ImageAsync("Band/folder.jpg", 300, 300);
        await ImageAsync("Band/artist.png", 200, 200);
        await ImageAsync("Band/Album/folder.jpg", 400, 400);
        TestTags hits = new() { Album = "Hits", AlbumArtist = "Various Artists" };
        await AudioAsync("Compilations/Hits/01.mp3", tags: hits with { Title = "Hit", Artist = "Solo" });
        await ImageAsync("Compilations/folder.jpg", 300, 300);

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        using AssertionScope scope = new();
        (await LocalPictureFileOfAsync(db, "Band")).Should().Be("Band/artist.png");
        (await LocalPictureFileOfAsync(db, "Guest")).Should().BeNull();
        (await LocalPictureFileOfAsync(db, "Solo")).Should().BeNull();
        (await LocalPictureFileOfAsync(db, "Various Artists")).Should().BeNull();
    }

    [Test]
    public async Task Rescan_ChangedPicturesOfTheArtistFolder_ChangeAndClearThePictureOfTheArtist()
    {
        await AudioAsync("Band/Album/01 - One.mp3", tags: new TestTags { Artist = "Band", Album = "Album" });
        await ImageAsync("Band/artist.png", 300, 300);
        await ScanAsync();
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            (await LocalPictureFileOfAsync(db, "Band")).Should().Be("Band/artist.png");
        }

        File.Delete(_media.Combine("Band/artist.png"));
        await ImageAsync("Band/artist.jpg", 100, 100);
        await ScanAsync();
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            (await LocalPictureFileOfAsync(db, "Band")).Should().Be("Band/artist.jpg");
        }

        File.Delete(_media.Combine("Band/artist.jpg"));
        await ScanAsync();
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            (await LocalPictureFileOfAsync(db, "Band")).Should().BeNull();
        }
    }

    [TestCase("Band/folder.jpg")]
    [TestCase("Band/photo.jpg")]
    [TestCase("Band/band.jpg")]
    public async Task Scan_ArtistPictureWithAnotherNameThanArtist_IsNoArtistPicture(string path)
    {
        await AudioAsync("Band/01 - One.mp3", tags: new TestTags { Artist = "Band", Title = "One" });
        await ImageAsync(path, 300, 300);

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        (await LocalPictureFileOfAsync(db, "Band")).Should().BeNull();
    }

    [Test]
    public async Task Scan_EmbeddedCover_IsATrackCoverAfterThePictureFile()
    {
        string source = _media.Combine("source/picture.jpg");
        await TestMediaGenerator.CreateImageAsync(source, 120, 120);
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine("Embedded.mp3"),
            AudioFormat.Mp3,
            embeddedCoverPath: source);
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine("Both.mp3"),
            AudioFormat.Mp3,
            embeddedCoverPath: source);
        await ImageAsync("Both.jpg", 300, 300);
        File.Delete(source);

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Track embedded = await LoadTrackAsync(db, "EMBEDDED");
        embedded.Covers.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new
            {
                Source = CoverSource.Embedded,
                Width = 120,
                Height = 120,
                MimeType = "image/jpeg",
                IsPrimary = true,
            });
        Track both = await LoadTrackAsync(db, "BOTH");
        both.Covers.OrderByDescending(cover => cover.IsPrimary).Select(cover => cover.Source)
            .Should().Equal(CoverSource.File, CoverSource.Embedded);
    }

    [Test]
    public async Task Scan_FilesWithoutTags_DeriveTheMetadataFromTheirPaths()
    {
        await AudioAsync("Artist/Album/01 - Title.mp3");
        await AudioAsync("Artist/Album/CD2/03 Disc Title.mp3");
        await AudioAsync("Artist/Song.mp3");
        await AudioAsync("Artist2 - Album2/02. Named.mp3");
        await AudioAsync("A - X.mp3");
        await AudioAsync("A - Y.mp3");
        await AudioAsync("B - Z.mp3");
        await AudioAsync("weird.mp3");

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Track> tracks = await db.Tracks.Include(track => track.Artist).Include(track => track.Album).ToListAsync();
        Describe(tracks, "Artist/Album", "01 - Title").Should().Be(("Title", "Artist", "Album", 1, null));
        Describe(tracks, "Artist/Album/CD2", "03 Disc Title").Should().Be(("Disc Title", "Artist", "Album", 3, 2));
        Describe(tracks, "Artist", "Song").Should().Be(("Song", "Artist", null, null, null));
        Describe(tracks, "Artist2 - Album2", "02. Named").Should().Be(("Named", "Artist2", "Album2", 2, null));
        Describe(tracks, string.Empty, "A - X").Should().Be(("X", "A", null, null, null));
        Describe(tracks, string.Empty, "B - Z").Should().Be(("Z", "B", null, null, null));
        Track weird = tracks.Single(track => track.BaseName == "weird");
        weird.Title.Should().Be("weird");
        weird.MetadataSource.Should().Be(TrackMetadataSource.FileName);
        tracks.Single(track => track.BaseName == "01 - Title").MetadataSource.Should().Be(TrackMetadataSource.Path);
        (await LoadAlbumAsync(db, "Album")).Tracks.Should().HaveCount(2);
    }

    [Test]
    public async Task Scan_FilesInTheRootWithACommonPattern_UseIt()
    {
        await AudioAsync("01 - A - X.mp3");
        await AudioAsync("02 - B - Y.mp3");
        await AudioAsync("03 - C - Z.mp3");

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Track> tracks = await db.Tracks.Include(track => track.Artist).Include(track => track.Album).ToListAsync();
        Describe(tracks, string.Empty, "02 - B - Y").Should().Be(("Y", "B", null, 2, null));
    }

    [Test]
    public async Task Scan_TaggedFiles_PreferTheTagsAndFillMissingFieldsFromThePath()
    {
        await AudioAsync("Wrong Artist/Wrong Album/09 - Wrong.mp3", tags: new TestTags
        {
            Title = "Right Title",
            Artist = "Right Artist",
            Album = "Right Album",
            Track = "4",
            Date = "1999",
            Genre = "Jazz",
        });
        await AudioAsync("Folder Artist/Folder Album/05 Name.flac", AudioFormat.Flac, tags: new TestTags
        {
            Title = "Tagged",
            Artist = "Folder Artist",
        });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Track> tracks = await db.Tracks
            .Include(track => track.Genre)
            .Include(track => track.Artist)
            .Include(track => track.Album)
            .ToListAsync();
        Track right = tracks.Single(track => track.Title == "Right Title");
        (right.Artist!.Name, right.Album!.Title, right.TrackNumber, right.Year, right.Genre?.Name)
            .Should().Be(("Right Artist", "Right Album", 4, 1999, "Jazz"));
        right.MetadataSource.Should().Be(TrackMetadataSource.Tags);
        Track partial = tracks.Single(track => track.Title == "Tagged");
        (partial.Album!.Title, partial.TrackNumber).Should().Be(("Folder Album", 5));
    }

    [Test]
    public async Task Scan_NamesWithEqualNormalizedNames_FindTheSameArtistAlbumAndGenre()
    {
        await AudioAsync("One/01.mp3", tags: new TestTags
        {
            Title = "First",
            Artist = "K.Flay",
            Album = "Solutions",
            Genre = "Hip-Hop",
        });
        await ScanAsync();
        await AudioAsync("Two/02.mp3", tags: new TestTags
        {
            Title = "Second",
            Artist = "k flay",
            Album = "SOLUTIONS",
            Genre = "hip hop",
        });
        // ID3v2.3 tags of MP3 files split artists at slashes.
        await AudioAsync(
            "Three/03.flac",
            AudioFormat.Flac,
            tags: new TestTags { Title = "Third", Artist = "K/DA", Genre = "Pop" });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Track> tracks = await db.Tracks
            .Include(track => track.Artist)
            .Include(track => track.Album)
            .Include(track => track.Genre)
            .ToListAsync();
        Track first = tracks.Single(track => track.Title == "First");
        Track second = tracks.Single(track => track.Title == "Second");
        (second.ArtistId, second.AlbumId, second.GenreId).Should().Be((first.ArtistId, first.AlbumId, first.GenreId));
        (first.Artist!.Name, first.Artist.NormalizedName).Should().Be(("K.Flay", "kflay"));
        // The title of an album follows the spelling of its songs, as before.
        (first.Album!.Title, first.Album.NormalizedTitle).Should().Be(("SOLUTIONS", "solutions"));
        (first.Genre!.Name, first.Genre.NormalizedName).Should().Be(("Hip-Hop", "hiphop"));
        tracks.Single(track => track.Title == "Third").Artist!.NormalizedName.Should().Be("kda");
        (await db.Artists.CountAsync(), await db.Albums.CountAsync(), await db.Genres.CountAsync())
            .Should().Be((2, 1, 2));
    }

    [Test]
    public async Task Scan_PlaceholderGenres_GiveTheSongNoGenreAndLeaveTheTagAlone()
    {
        await AudioAsync("Music.mp3", tags: new TestTags { Title = "Placeholder", Genre = "Music" });
        await AudioAsync("Unknown.flac", AudioFormat.Flac, tags: new TestTags { Title = "Other", Genre = "un-known" });
        await AudioAsync("Metal.mp3", tags: new TestTags { Title = "Real", Genre = "Metal" });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Track> tracks = await db.Tracks.Include(track => track.Files).ToListAsync();
        tracks.Single(track => track.Title == "Placeholder").GenreId.Should().BeNull();
        tracks.Single(track => track.Title == "Other").GenreId.Should().BeNull();
        tracks.Single(track => track.Title == "Real").GenreId.Should().NotBeNull();
        (await db.Genres.Select(genre => genre.Name).ToListAsync()).Should().Equal("Metal");
        tracks.Single(track => track.Title == "Placeholder").Files.Single().Tags.Genre.Should().Be("Music");
        using var file = TagLib.File.Create(_media.Combine("Music.mp3"));
        file.Tag.FirstGenre.Should().Be("Music");
    }

    [Test]
    public async Task UpdateSettings_ChangedPlaceholderGenres_ApplyToTheSongsAtOnce()
    {
        await AudioAsync("Music.mp3", tags: new TestTags { Title = "Placeholder", Genre = "Music" });
        await AudioAsync("Metal.mp3", tags: new TestTags { Title = "Real", Genre = "Metal" });
        await ScanAsync();

        try
        {
            // Without "Music" in the list, the song gets its genre back from its stored tags, without a scan.
            await UpdatePlaceholderGenresAsync(["Unknown"]);
            await using (WaveMpDbContext db = _database.CreateDbContext())
            {
                (await GenreOfAsync(db, "Placeholder")).Should().Be("Music");
                (await GenreOfAsync(db, "Real")).Should().Be("Metal");
            }

            // With "Metal" in the list, its song has no genre any more and the genre itself goes.
            await UpdatePlaceholderGenresAsync(["Unknown", "METAL"]);
            await using (WaveMpDbContext db = _database.CreateDbContext())
            {
                (await GenreOfAsync(db, "Placeholder")).Should().Be("Music");
                (await GenreOfAsync(db, "Real")).Should().BeNull();
                (await db.Genres.Select(genre => genre.Name).ToListAsync()).Should().Equal("Music");
            }
        }
        finally
        {
            await UpdatePlaceholderGenresAsync(PlaceholderGenres.Defaults);
        }

        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            (await GenreOfAsync(db, "Placeholder")).Should().BeNull();
            (await GenreOfAsync(db, "Real")).Should().Be("Metal");
        }
    }

    [Test]
    public async Task Scan_MusicBrainzIds_FindArtistAndAlbumBeforeTheirNames()
    {
        const string ArtistId = "5b11f4ce-a62d-471e-81fc-a69a8278c7da";
        const string ReleaseId = "1d4a1b46-3c5f-4a3e-9d1d-1a0c6c1b2e3f";
        await AudioAsync("Old/01.mp3", tags: new TestTags
        {
            Title = "Old Name",
            Artist = "Mononym",
            Album = "Debut",
            MusicBrainzArtistId = ArtistId,
            MusicBrainzAlbumId = ReleaseId,
        });
        await ScanAsync();
        await AudioAsync("New/02.flac", AudioFormat.Flac, tags: new TestTags
        {
            Title = "New Name",
            Artist = "The Artist Formerly Known As Mononym",
            Album = "Debut (Remastered)",
            MusicBrainzArtistId = ArtistId,
            MusicBrainzAlbumId = ReleaseId,
        });
        await AudioAsync("Other/03.mp3", tags: new TestTags
        {
            Title = "Same Name",
            Artist = "Mononym",
            Album = "Debut",
            MusicBrainzArtistId = "a74b1b7f-71a5-4011-9441-d0b5e4122711",
        });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Track> tracks = await db.Tracks.Include(track => track.Artist).Include(track => track.Album).ToListAsync();
        Track old = tracks.Single(track => track.Title == "Old Name");
        Track renamed = tracks.Single(track => track.Title == "New Name");
        (renamed.ArtistId, renamed.AlbumId).Should().Be((old.ArtistId, old.AlbumId));
        old.Artist!.Name.Should().Be("Mononym");
        old.Artist.MusicBrainzArtistId.Should().Be(Guid.Parse(ArtistId));
        (old.Album!.Title, old.Album.MusicBrainzReleaseId).Should().Be(("Debut", Guid.Parse(ReleaseId)));

        // The name finds the artist when the id is unknown.
        tracks.Single(track => track.Title == "Same Name").ArtistId.Should().Be(old.ArtistId);
    }

    [Test]
    public async Task Scan_FeaturingWithSeveralArtistIdsInATag_SplitsTheArtistsAndFindsThemByTheirNames()
    {
        await AudioAsync("Duet/01.mp3", tags: new TestTags
        {
            Title = "Duet",
            Artist = "Singer feat. Rapper",
            MusicBrainzArtistId = "5b11f4ce-a62d-471e-81fc-a69a8278c7da/a74b1b7f-71a5-4011-9441-d0b5e4122711",
        });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.Artists.Select(artist => new { artist.NormalizedName, artist.MusicBrainzArtistId }).ToListAsync())
            .Should().BeEquivalentTo([
                new { NormalizedName = "singer", MusicBrainzArtistId = (Guid?)null },
                new { NormalizedName = "rapper", MusicBrainzArtistId = (Guid?)null },
            ]);
        (await db.TrackArtistCredits.OrderBy(credit => credit.Position)
                .Select(credit => new { credit.Artist!.Name, credit.Role })
                .ToListAsync())
            .Should().Equal(
                new { Name = "Singer", Role = ArtistRole.Main },
                new { Name = "Rapper", Role = ArtistRole.Featured });
    }

    [Test]
    public async Task Scan_ArtistsFieldWithSeveralValues_CreditsEveryArtistInItsOrder()
    {
        await AudioAsync("Duet/01.flac", AudioFormat.Flac, new TestTags { Title = "Duet", Artist = "Display Text" });
        SetXiphField("Duet/01.flac", "ARTISTS", "Simon & Garfunkel", "AC/DC");

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Track track = await db.Tracks.Include(track => track.Artist).SingleAsync();
        track.Artist!.Name.Should().Be("Simon & Garfunkel");
        (await CreditsAsync(db, track.Id)).Should().Equal(
            ("Simon & Garfunkel", ArtistRole.Main),
            ("AC/DC", ArtistRole.Main));
        (await db.Artists.CountAsync(artist => artist.Name == "Display Text")).Should().Be(0);
    }

    [Test]
    public async Task Scan_NamesWithAmbiguousSeparators_AreNeverSplit()
    {
        await AudioAsync("Mix/01.mp3", tags: new TestTags { Title = "One", Artist = "Earth, Wind & Fire" });
        await AudioAsync("Mix/02.mp3", tags: new TestTags { Title = "Two", Artist = "AC/DC" });
        await AudioAsync("Mix/03.mp3", tags: new TestTags { Title = "Three", Artist = "Simon & Garfunkel" });
        await AudioAsync("Mix/04.mp3", tags: new TestTags { Title = "Four", Artist = "Marshmello x Anne-Marie" });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.Artists.Select(artist => artist.Name).ToListAsync()).Should().BeEquivalentTo(
            ["Earth, Wind & Fire", "AC/DC", "Simon & Garfunkel", "Marshmello x Anne-Marie"]);
        (await db.TrackArtistCredits.CountAsync()).Should().Be(4);
    }

    [Test]
    public async Task Scan_AlbumWithSeveralAlbumArtists_IsOneAlbumOfAllOfThem()
    {
        TestTags tags = new() { Album = "Together", Artist = "Bob Sinclar" };
        await AudioAsync("Together/01.flac", AudioFormat.Flac, tags with { Title = "One" });
        await AudioAsync("Together/02.flac", AudioFormat.Flac, tags with { Title = "Two", Artist = "K.Flay" });
        SetXiphField("Together/01.flac", "ALBUMARTISTS", "Bob Sinclar", "K.Flay");
        SetXiphField("Together/02.flac", "ALBUMARTISTS", "Bob Sinclar", "K.Flay");

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Album album = await db.Albums
            .Include(album => album.Tracks)
            .Include(album => album.ArtistCredits.OrderBy(credit => credit.Position))
            .ThenInclude(credit => credit.Artist)
            .SingleAsync();
        album.Tracks.Should().HaveCount(2);
        album.ArtistCredits.Select(credit => credit.Artist!.Name).Should().Equal("Bob Sinclar", "K.Flay");
        album.AlbumArtistId.Should().Be(album.ArtistCredits.First().ArtistId);
    }

    [Test]
    public async Task Rescan_FeaturedArtistRemoved_DropsItsCreditAndTheArtist()
    {
        await AudioAsync("Song/01.mp3", tags: new TestTags { Title = "Song", Artist = "Bob Sinclar feat. K.Flay" });
        await ScanAsync();

        await ChangeAudioAsync("Song/01.mp3", new TestTags { Title = "Song", Artist = "Bob Sinclar" });
        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Track track = await db.Tracks.SingleAsync();
        (await CreditsAsync(db, track.Id)).Should().Equal(("Bob Sinclar", ArtistRole.Main));
        (await db.Artists.Select(artist => artist.Name).ToListAsync()).Should().Equal("Bob Sinclar");
    }

    [Test]
    public async Task Scan_SamplerWithoutAlbumArtistTags_IsAnAlbumPerArtist()
    {
        await AudioAsync("Sampler/Hits/01.mp3", tags: new TestTags { Title = "One", Artist = "A", Album = "Hits" });
        await AudioAsync("Sampler/Hits/02.mp3", tags: new TestTags { Title = "Two", Artist = "B", Album = "Hits" });
        await AudioAsync("Solo/Record/01.mp3", tags: new TestTags { Title = "Three", Artist = "C", Album = "Record" });
        await AudioAsync("Solo/Record/02.mp3", tags: new TestTags { Title = "Four", Artist = "C", Album = "Record" });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Album> hits = await db.Albums
            .Include(album => album.AlbumArtist)
            .Include(album => album.Tracks)
            .Where(album => album.Title == "Hits")
            .ToListAsync();
        hits.Select(album => (album.AlbumArtist!.Name, album.Tracks.Count, album.IsCompilation))
            .Should().BeEquivalentTo([("A", 1, false), ("B", 1, false)]);
        Album record = await LoadAlbumAsync(db, "Record");
        record.AlbumArtist!.Name.Should().Be("C");
        record.Tracks.Should().HaveCount(2);
        (await db.Artists.Select(artist => artist.Name).ToListAsync()).Should().BeEquivalentTo("A", "B", "C");
    }

    [Test]
    public async Task Scan_CompilationWithAlbumArtistTag_StaysOneAlbum()
    {
        TestTags hits = new() { Album = "Hits", AlbumArtist = "Various Artists" };
        await AudioAsync("Hits/01.mp3", tags: hits with { Title = "One", Artist = "A" });
        await AudioAsync("Hits/02.mp3", tags: hits with { Title = "Two", Artist = "B feat. C" });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Album album = await LoadAlbumAsync(db, "Hits");
        album.AlbumArtist!.Name.Should().Be("Various Artists");
        album.Tracks.Should().HaveCount(2);
        album.IsCompilation.Should().BeTrue();
    }

    [TestCase(" various ARTISTS ", true)]
    [TestCase("Various Artists Collective", false)]
    [TestCase("Various", false)]
    public async Task Scan_AlbumArtist_MarksTheAlbumAsCompilationOnlyForVariousArtists(
        string albumArtist,
        bool isCompilation)
    {
        TestTags hits = new() { Album = "Hits", AlbumArtist = albumArtist };
        await AudioAsync("Hits/01.mp3", tags: hits with { Title = "One", Artist = "A" });
        await AudioAsync("Hits/02.mp3", tags: hits with { Title = "Two", Artist = "B" });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        (await LoadAlbumAsync(db, "Hits")).IsCompilation.Should().Be(isCompilation);
    }

    // MP4 cpil, the Vorbis comment COMPILATION of FLAC and Ogg, and for MP3 the user text frame that ffmpeg writes
    // (found through ffprobe); the frame TCMP is covered by the next test.
    [TestCase(AudioFormat.Mp3, "mp3")]
    [TestCase(AudioFormat.M4a, "m4a")]
    [TestCase(AudioFormat.Flac, "flac")]
    [TestCase(AudioFormat.Opus, "opus")]
    public async Task Scan_CompilationFlagOnOneSong_MarksItsAlbumAsCompilation(AudioFormat format, string extension)
    {
        TestTags mix = new() { Album = "Mix", AlbumArtist = "DJ" };
        await AudioAsync($"Mix/01.{extension}", format, mix with { Title = "One", Artist = "A", Compilation = "1" });
        await AudioAsync($"Mix/02.{extension}", format, mix with { Title = "Two", Artist = "B" });
        await AudioAsync(
            $"Band/Record/01.{extension}",
            format,
            new TestTags { Title = "Three", Artist = "C", Album = "Record", Compilation = "0" });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Album album = await LoadAlbumAsync(db, "Mix");
        album.Tracks.Should().HaveCount(2);
        album.IsCompilation.Should().BeTrue();
        (await LoadAlbumAsync(db, "Record")).IsCompilation.Should().BeFalse();
    }

    [Test]
    public async Task Scan_Id3TcmpFrame_MarksTheAlbumAsCompilation()
    {
        await AudioAsync("Mix/01.mp3", tags: new TestTags { Title = "One", Artist = "A", Album = "Mix" });
        SetTcmpFrame("Mix/01.mp3");

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        (await LoadAlbumAsync(db, "Mix")).IsCompilation.Should().BeTrue();
    }

    [Test]
    public async Task Scan_FlaggedSongInAnotherFolder_KeepsTheAlbumACompilationWhenOnlyOneFolderIsReadAgain()
    {
        TestTags mix = new() { Album = "Mix", AlbumArtist = "DJ" };
        await AudioAsync("Mix/CD1/01.mp3", tags: mix with { Title = "One", Artist = "A", Compilation = "1" });
        await AudioAsync("Mix/CD2/01.mp3", tags: mix with { Title = "Two", Artist = "B" });
        await ScanAsync();

        await ChangeAudioAsync("Mix/CD2/01.mp3", mix with { Title = "Two again", Artist = "B" });
        (await RefreshAsync("Mix/CD2", "Mix/CD2/01.mp3")).Should().BeTrue();

        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            Album album = await LoadAlbumAsync(db, "Mix");
            album.Tracks.Should().HaveCount(2);
            album.IsCompilation.Should().BeTrue();
        }

        // Without the flag on any song, the album is no compilation any more.
        await ChangeAudioAsync("Mix/CD1/01.mp3", mix with { Title = "One", Artist = "A" });
        await ScanAsync();

        await using WaveMpDbContext after = _database.CreateDbContext();
        (await LoadAlbumAsync(after, "Mix")).IsCompilation.Should().BeFalse();
    }

    [Test]
    public async Task Rescan_FilesReadByAnOlderVersion_MarkTheirAlbumsAsCompilations()
    {
        await AudioAsync("Mix/01.mp3", tags: new TestTags { Title = "One", Artist = "A", Album = "Mix" });
        SetTcmpFrame("Mix/01.mp3");
        await AudioAsync("Hits/01.mp3", tags: new TestTags { Album = "Hits", AlbumArtist = "Various Artists" });
        await ScanAsync();

        // The library as the version before the compilation flag left it: no flags and no compilations.
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            await db.MediaFiles.ExecuteUpdateAsync(setters => setters
                .SetProperty(file => file.MetadataVersion, 1)
                .SetProperty(file => file.Tags.IsCompilation, false));
            await db.Albums.ExecuteUpdateAsync(setters => setters.SetProperty(album => album.IsCompilation, false));
        }

        ScanResult result = await ScanAsync();

        result.Statistics.FilesUpdated.Should().Be(2);
        await using WaveMpDbContext after = _database.CreateDbContext();
        (await after.Albums.Select(album => album.IsCompilation).ToListAsync()).Should().Equal(true, true);
        (await after.MediaFiles.SingleAsync(file => file.RelativePath == "Mix/01.mp3")).Tags.IsCompilation
            .Should().BeTrue();
    }

    [Test]
    public async Task Scan_MoodTags_AreStoredByIdAndJoinedByTheirNormalizedNames()
    {
        await AudioAsync("One/01.flac", AudioFormat.Flac, new TestTags { Title = "First", Mood = "Feel-Good" });
        await AudioAsync("Two/02.mp3", tags: new TestTags { Title = "Second", Mood = " feel good " });
        await AudioAsync("Two/03.flac", AudioFormat.Flac, new TestTags { Title = "Third", Mood = "Calm" });
        await AudioAsync("Two/04.mp3", tags: new TestTags { Title = "Fourth" });

        await ScanAsync();

        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            List<Track> tracks = await db.Tracks.Include(track => track.Mood).ToListAsync();
            Track first = tracks.Single(track => track.Title == "First");
            tracks.Single(track => track.Title == "Second").MoodId.Should().Be(first.MoodId);
            (first.Mood!.Name, first.Mood.NormalizedName).Should().Be(("Feel-Good", "feelgood"));
            tracks.Single(track => track.Title == "Third").Mood!.Name.Should().Be("Calm");
            tracks.Single(track => track.Title == "Fourth").MoodId.Should().BeNull();
            (await db.Moods.CountAsync()).Should().Be(2);
            (await db.MediaFiles.SingleAsync(file => file.RelativePath == "Two/02.mp3")).Tags.Mood
                .Should().Be("feel good");
        }

        // A song that loses its mood tag loses its mood; a mood without songs goes, the other one stays.
        await ChangeAudioAsync("Two/03.flac", new TestTags { Title = "Third" });
        await ScanAsync();

        await using WaveMpDbContext after = _database.CreateDbContext();
        (await after.Tracks.SingleAsync(track => track.Title == "Third")).MoodId.Should().BeNull();
        (await after.Moods.Select(mood => mood.Name).ToListAsync()).Should().Equal("Feel-Good");
    }

    [Test]
    public async Task Rescan_FilesReadBeforeTheMood_GetTheirMoodAndKeepTheSongsWithTheirData()
    {
        await AudioAsync("Album/01.mp3", tags: new TestTags { Title = "One", Album = "Album", Mood = "Happy" });
        await AudioAsync("Other/02.flac", AudioFormat.Flac, new TestTags { Title = "Two", Album = "Other" });
        await ScanAsync();
        (User user, Guid trackId) = await GiveSimpleSongDataAsync("Album");
        Dictionary<string, Guid> ids;

        // The library as the migration to the moods leaves it: files read by the previous version, no moods.
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            await db.MediaFiles.ExecuteUpdateAsync(setters => setters
                .SetProperty(file => file.MetadataVersion, 4)
                .SetProperty(file => file.Tags.Mood, (string?)null));
            await db.Tracks.ExecuteUpdateAsync(setters => setters.SetProperty(track => track.MoodId, (Guid?)null));
            await db.Moods.ExecuteDeleteAsync();
            ids = await db.Tracks.ToDictionaryAsync(track => track.Title, track => track.Id);
        }

        ScanResult result = await ScanAsync();

        result.Statistics.FilesUpdated.Should().Be(2);
        result.Statistics.TracksAdded.Should().Be(0);
        await using WaveMpDbContext after = _database.CreateDbContext();
        List<Track> tracks = await after.Tracks.Include(track => track.Mood).ToListAsync();
        tracks.ToDictionary(track => track.Title, track => track.Id).Should().BeEquivalentTo(ids);
        tracks.Single(track => track.Title == "One").Mood!.Name.Should().Be("Happy");
        tracks.Single(track => track.Title == "Two").MoodId.Should().BeNull();
        (await after.MediaFiles.Select(file => file.MetadataVersion).Distinct().ToListAsync())
            .Should().Equal(ScannerVersions.AudioMetadata);
        (await after.Favorites.CountAsync(favorite => favorite.UserId == user.Id && favorite.TrackId == trackId))
            .Should().Be(1);
        (await after.TrackRatings.CountAsync(rating => rating.UserId == user.Id && rating.TrackId == trackId))
            .Should().Be(1);
        (await after.PlayHistory.CountAsync(play => play.UserId == user.Id && play.TrackId == trackId))
            .Should().Be(1);
        (await after.PlaylistEntries.CountAsync(entry => entry.TrackId == trackId)).Should().Be(1);
    }

    [Test]
    public async Task Scan_SameArtistAndAlbumInSeveralFolders_IsOneAlbumAndFoldersDoNotDefineAlbums()
    {
        await AudioAsync("One/01.mp3", tags: new TestTags { Title = "A", Artist = "K.Flay", Album = "2 Weak" });
        await AudioAsync("Two/02.mp3", tags: new TestTags { Title = "B", Artist = " k.flay", Album = "2 WEAK " });
        await AudioAsync("One/03.mp3", tags: new TestTags { Title = "C", Artist = "Someone", Album = "2 Weak" });
        await AudioAsync("One/04.mp3", tags: new TestTags { Title = "D", Artist = "K.Flay", Album = "2 Weaker" });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Track> tracks = await db.Tracks.ToListAsync();
        Guid AlbumOf(string title) => tracks.Single(track => track.Title == title).AlbumId!.Value;
        AlbumOf("B").Should().Be(AlbumOf("A"));
        AlbumOf("C").Should().NotBe(AlbumOf("A"));
        AlbumOf("D").Should().NotBe(AlbumOf("A"));
        (await db.Albums.CountAsync()).Should().Be(3);
    }

    [Test]
    public async Task Scan_AlbumsOfAnOlderGroupingVersion_AreFormedAgainWithoutChangedFiles()
    {
        await AudioAsync("Sampler/Hits/01.mp3", tags: new TestTags { Title = "One", Artist = "A", Album = "Hits" });
        await AudioAsync("Sampler/Hits/02.mp3", tags: new TestTags { Title = "Two", Artist = "B", Album = "Hits" });
        await ImageAsync("Sampler/Hits/cover.jpg", 100, 100);
        await ScanAsync();

        // An album as an older version formed it: one compilation for both tracks, with an outdated key.
        var stale = Guid.CreateVersion7();
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            db.Albums.Add(new Album
            {
                Id = stale,
                Title = "Hits",
                NormalizedTitle = "HITS",
                AlbumKey = new string('0', 64),
                IsCompilation = true,
                FirstSeenAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
            await db.Tracks.ExecuteUpdateAsync(setters => setters.SetProperty(track => track.AlbumId, stale));
            await db.MediaSources.ExecuteUpdateAsync(setters =>
                setters.SetProperty(source => source.AlbumGroupingVersion, 1));
        }

        ScanResult result = await ScanAsync();

        result.Statistics.FilesUpdated.Should().Be(0);
        result.Statistics.TracksUpdated.Should().Be(2);
        await using WaveMpDbContext after = _database.CreateDbContext();
        (await after.Albums.AnyAsync(album => album.Id == stale)).Should().BeFalse();
        List<Album> albums = await after.Albums
            .Include(album => album.AlbumArtist)
            .Include(album => album.Covers)
            .ToListAsync();
        albums.Select(album => album.AlbumArtist!.Name).Should().BeEquivalentTo("A", "B");
        albums.Should().AllSatisfy(album => album.Covers.Should().ContainSingle());
        (await after.MediaSources.Select(source => source.AlbumGroupingVersion).Distinct().ToListAsync())
            .Should().Equal(ScannerVersions.AlbumGrouping);
    }

    [Test]
    public async Task Scan_TemplateSwitchedToFileBased_CleansTheTitlesAgainWithoutReadingTheFiles()
    {
        await AudioAsync(
            "Alan Walker/Faded.mp3",
            tags: new TestTags { Title = "ALAN WALKER - Faded", Artist = "Alan Walker" });
        await AudioAsync(
            "Alan Walker/Exact.mp3",
            tags: new TestTags { Title = "Alan Walker - Exact", Artist = "Alan Walker" });
        OrganizingSettings current = new();
        ISettingsSnapshot<OrganizingSettings> organizing = Substitute.For<ISettingsSnapshot<OrganizingSettings>>();
        organizing.Current.Returns(_ => current);
        await using ServiceProvider services = CreateServices(
            _media.Path,
            collection => collection.AddSingleton(organizing));

        await ScanAsync(services: services);
        Dictionary<string, (Guid Id, string Title)> folderBased = await TitlesAsync();
        current = new OrganizingSettings { LayoutTemplate = "{Artist} - {Title}" };
        ScanResult switched = await ScanAsync(services: services);
        Dictionary<string, (Guid Id, string Title)> fileBased = await TitlesAsync();
        ScanResult again = await ScanAsync(services: services);

        folderBased.Values.Select(track => track.Title).Should().BeEquivalentTo("ALAN WALKER - Faded", "Exact");
        switched.Statistics.FilesAdded.Should().Be(0);
        switched.Statistics.FilesUpdated.Should().Be(0);
        switched.Statistics.TracksUpdated.Should().Be(1);
        fileBased.Should().BeEquivalentTo(new Dictionary<string, (Guid Id, string Title)>
        {
            ["FADED"] = (folderBased["FADED"].Id, "Faded"),
            ["EXACT"] = (folderBased["EXACT"].Id, "Exact"),
        });
        again.Statistics.TracksUpdated.Should().Be(0);
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.MediaSources.SingleAsync()).TitleCleaning.Should().Be(TitleCleaningMode.LooseArtist);
        (await db.MediaFiles.SingleAsync(file => file.FileName == "Faded.mp3")).Tags.Title
            .Should().Be("ALAN WALKER - Faded");

        async Task<Dictionary<string, (Guid Id, string Title)>> TitlesAsync()
        {
            await using WaveMpDbContext tracks = _database.CreateDbContext();
            return await tracks.Tracks.ToDictionaryAsync(
                track => track.NormalizedBaseName,
                track => (track.Id, track.Title));
        }
    }

    [TestCase(AudioFormat.Mp3, "mp3")]
    [TestCase(AudioFormat.M4a, "m4a")]
    [TestCase(AudioFormat.Flac, "flac")]
    [TestCase(AudioFormat.Opus, "opus")]
    public async Task Scan_CompilationFlagWithoutAlbumArtist_IsOneAlbumOfTheFolder(AudioFormat format, string extension)
    {
        TestTags hits = new() { Album = "Hits", Compilation = "1" };
        await AudioAsync($"Hits/01.{extension}", format, hits with { Title = "One", Artist = "A" });
        await AudioAsync($"Hits/02.{extension}", format, hits with { Title = "Two", Artist = "B" });
        await AudioAsync(
            $"Hits/03.{extension}",
            format,
            hits with { Title = "Three", Artist = "C", AlbumArtist = " " });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Album album = await db.Albums.Include(item => item.Tracks).ThenInclude(track => track.Artist).SingleAsync();
        (album.Title, album.AlbumArtistId, album.IsCompilation).Should().Be(("Hits", (Guid?)null, true));
        album.Tracks.Select(track => (track.Title, track.Artist!.Name))
            .Should().BeEquivalentTo([("One", "A"), ("Two", "B"), ("Three", "C")]);
        (await db.Artists.Select(artist => artist.Name).ToListAsync()).Should().BeEquivalentTo("A", "B", "C");
    }

    [Test]
    public async Task Scan_Id3TcmpFramesWithoutAlbumArtist_AreOneAlbum()
    {
        await AudioAsync("Hits/01.mp3", tags: new TestTags { Title = "One", Artist = "A", Album = "Hits" });
        await AudioAsync("Hits/02.mp3", tags: new TestTags { Title = "Two", Artist = "B", Album = "Hits" });
        SetTcmpFrame("Hits/01.mp3");
        SetTcmpFrame("Hits/02.mp3");

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Album album = await LoadAlbumAsync(db, "Hits");
        (album.AlbumArtistId, album.Tracks.Count, album.IsCompilation).Should().Be(((Guid?)null, 2, true));
    }

    [Test]
    public async Task Scan_CompilationFlagInASamplerFolder_TakesNoAlbumArtistFromTheFolder()
    {
        await AudioAsync("Sampler/Hits/01 - A - One.mp3", tags: new TestTags { Compilation = "1" });
        await AudioAsync("Sampler/Hits/02 - B - Two.mp3", tags: new TestTags { Compilation = "1" });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Album album = await LoadAlbumAsync(db, "Hits");
        (album.AlbumArtistId, album.Tracks.Count, album.IsCompilation).Should().Be(((Guid?)null, 2, true));
        (await db.Artists.Select(artist => artist.Name).ToListAsync()).Should().BeEquivalentTo("A", "B");
    }

    [Test]
    public async Task Scan_CompilationsOfTheSameNameInTwoFolders_AreTwoAlbums()
    {
        TestTags hits = new() { Album = "Hits", Compilation = "1" };
        await AudioAsync("One/Hits/01.mp3", tags: hits with { Title = "One", Artist = "A" });
        await AudioAsync("One/Hits/02.mp3", tags: hits with { Title = "Two", Artist = "B" });
        await AudioAsync("Two/Hits/01.mp3", tags: hits with { Title = "Three", Artist = "A" });
        await AudioAsync("Two/Hits/02.mp3", tags: hits with { Title = "Four", Artist = "B" });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Album> albums = await db.Albums.Include(album => album.Tracks).ToListAsync();
        albums.Should().HaveCount(2);
        albums.Should().AllSatisfy(album =>
        {
            (album.AlbumArtistId, album.Tracks.Count, album.IsCompilation).Should().Be(((Guid?)null, 2, true));
            album.Tracks.Select(track => track.DirectoryPath).Distinct().Should().ContainSingle();
        });
    }

    [Test]
    public async Task Scan_CompilationsOfTheSameNameAndFolderInTwoSources_AreTwoAlbums()
    {
        using TemporaryDirectory other = new();
        TestTags hits = new() { Album = "Hits", Compilation = "1" };
        await AudioAsync("Hits/01.mp3", tags: hits with { Title = "One", Artist = "A" });
        await AudioAsync("Hits/02.mp3", tags: hits with { Title = "Two", Artist = "B" });
        await TestMediaGenerator.CreateAudioAsync(
            other.Combine("Hits/01.mp3"),
            AudioFormat.Mp3,
            hits with { Title = "Three", Artist = "A" });
        await TestMediaGenerator.CreateAudioAsync(
            other.Combine("Hits/02.mp3"),
            AudioFormat.Mp3,
            hits with { Title = "Four", Artist = "B" });
        await AddSourceAsync("Other", other.Path);

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Album> albums = await db.Albums.Include(album => album.Tracks).ToListAsync();
        albums.Should().HaveCount(2);
        albums.Should().AllSatisfy(album =>
        {
            (album.AlbumArtistId, album.Tracks.Count, album.IsCompilation).Should().Be(((Guid?)null, 2, true));
            album.Tracks.Select(track => track.SourceId).Distinct().Should().ContainSingle();
        });
    }

    [Test]
    public async Task Scan_CompilationInDiscFolders_IsOneAlbumWithTheCoverOfTheFolderAbove()
    {
        TestTags hits = new() { Album = "Hits", Compilation = "1" };
        await AudioAsync("Hits/CD1/01.mp3", tags: hits with { Title = "One", Artist = "A" });
        await AudioAsync("Hits/CD2/01.mp3", tags: hits with { Title = "Two", Artist = "B" });
        await ImageAsync("Hits/cover.jpg", 100, 100);

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Album album = await LoadAlbumAsync(db, "Hits");
        (album.AlbumArtistId, album.Tracks.Count, album.IsCompilation).Should().Be(((Guid?)null, 2, true));
        album.Covers.Should().ContainSingle().Which.MediaFile!.RelativePath.Should().Be("Hits/cover.jpg");
    }

    [TestCase(null)]
    [TestCase("0")]
    public async Task Scan_SongsWithoutTheCompilationFlag_KeepTheRuleOfArtistAndAlbumName(string? flag)
    {
        TestTags hits = new() { Album = "Hits", Compilation = flag };
        await AudioAsync("One/01.mp3", tags: hits with { Title = "One", Artist = "A" });
        await AudioAsync("One/02.mp3", tags: hits with { Title = "Two", Artist = "B" });
        await AudioAsync("Two/01.mp3", tags: hits with { Title = "Three", Artist = "A" });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Album> albums = await db.Albums
            .Include(album => album.AlbumArtist)
            .Include(album => album.Tracks)
            .ToListAsync();
        albums.Select(album => (album.AlbumArtist!.Name, album.Tracks.Count, album.IsCompilation))
            .Should().BeEquivalentTo([("A", 2, false), ("B", 1, false)]);
    }

    [Test]
    public async Task Scan_CompilationFlagWithAlbumArtist_IsOneAlbumAcrossFolders()
    {
        TestTags mix = new() { Album = "Mix", AlbumArtist = "DJ", Compilation = "1" };
        await AudioAsync("One/01.mp3", tags: mix with { Title = "One", Artist = "A" });
        await AudioAsync("Two/01.mp3", tags: mix with { Title = "Two", Artist = "B" });

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Album album = await LoadAlbumAsync(db, "Mix");
        (album.AlbumArtist!.Name, album.Tracks.Count, album.IsCompilation).Should().Be(("DJ", 2, true));
    }

    [Test]
    public async Task Scan_CompilationsOfGroupingVersion2_AreFormedAgainAsOneAlbumWithoutReadingFiles()
    {
        (Dictionary<string, Guid> trackIds, Guid unaffectedAlbumId) = await CreateLibraryOfGroupingVersion2Async();

        ScanResult result = await ScanAsync();

        result.Statistics.FilesUpdated.Should().Be(0);
        result.Statistics.TracksUpdated.Should().Be(3);
        Guid albumId = await ExpectRegroupedCompilationAsync(trackIds, unaffectedAlbumId);

        ScanResult again = await ScanAsync();

        (again.Statistics.FilesUpdated, again.Statistics.TracksUpdated).Should().Be((0, 0));
        (await ExpectRegroupedCompilationAsync(trackIds, unaffectedAlbumId)).Should().Be(albumId);
    }

    [Test]
    public async Task Scan_RegroupWithoutTheMediaFolder_LeavesAConsistentLibraryAlthoughTheScanFails()
    {
        (Dictionary<string, Guid> trackIds, Guid unaffectedAlbumId) = await CreateLibraryOfGroupingVersion2Async();
        await using ServiceProvider services = CreateServices(_media.Combine("missing"));

        Func<Task> act = () => ScanAsync(services: services);

        (await act.Should().ThrowAsync<JobFailedException>()).Which.Code
            .Should().Be(JobErrorCode.MediaFolderNotFound);
        await ExpectRegroupedCompilationAsync(trackIds, unaffectedAlbumId);
    }

    [Test]
    public async Task Scan_RegroupOfADeactivatedSource_LeavesAConsistentLibraryAlthoughNoSourceCanBeScanned()
    {
        (Dictionary<string, Guid> trackIds, Guid unaffectedAlbumId) = await CreateLibraryOfGroupingVersion2Async();
        await SetActiveAsync(MediaSource.DefaultId, false);

        Func<Task> act = () => ScanAsync();

        (await act.Should().ThrowAsync<JobFailedException>()).Which.Code.Should().Be(JobErrorCode.NoMediaSources);
        await ExpectRegroupedCompilationAsync(trackIds, unaffectedAlbumId);
    }

    [Test]
    public async Task Scan_RegroupWithFailedCleanUp_KeepsTheOldVersionAndIsFinishedByTheNextScan()
    {
        (Dictionary<string, Guid> trackIds, Guid unaffectedAlbumId) = await CreateLibraryOfGroupingVersion2Async();
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            // The clean-up fails when it removes the old albums.
            await db.Database.ExecuteSqlRawAsync(
                """
                CREATE FUNCTION fail_album_delete() RETURNS trigger LANGUAGE plpgsql
                    AS 'BEGIN RAISE EXCEPTION ''albums cannot be deleted''; END';
                CREATE TRIGGER fail_album_delete BEFORE DELETE ON albums
                    FOR EACH ROW EXECUTE FUNCTION fail_album_delete();
                """);
        }

        try
        {
            Func<Task> act = () => ScanAsync();

            await act.Should().ThrowAsync<DbException>();
            await using WaveMpDbContext db = _database.CreateDbContext();
            (await db.MediaSources.SingleAsync()).AlbumGroupingVersion.Should().Be(2);
        }
        finally
        {
            await using WaveMpDbContext db = _database.CreateDbContext();
            await db.Database.ExecuteSqlRawAsync("DROP FUNCTION fail_album_delete() CASCADE");
        }

        ScanResult result = await ScanAsync();

        result.Statistics.FilesUpdated.Should().Be(0);
        await ExpectRegroupedCompilationAsync(trackIds, unaffectedAlbumId);
    }

    [Test]
    public async Task Scan_CompilationsOfGroupingVersion2_CarryTheDataOfTheOldAlbumsOverToTheNewOne()
    {
        (Dictionary<string, Guid> trackIds, Guid unaffectedAlbumId) = await CreateLibraryOfGroupingVersion2Async();
        Dictionary<string, Guid> oldAlbums = await OldHitsAlbumsAsync();
        AlbumData data = await GiveAlbumDataAsync(oldAlbums["Sampler"], oldAlbums["Guest"], oldAlbums["Other"]);

        await ScanAsync();

        Guid albumId = await ExpectRegroupedCompilationAsync(trackIds, unaffectedAlbumId);
        await ExpectAlbumDataAsync(albumId, data);
    }

    [Test]
    public async Task Scan_RegroupWithFailedCleanUp_CarriesTheAlbumDataOverWhenTheNextScanFinishesIt()
    {
        (Dictionary<string, Guid> trackIds, Guid unaffectedAlbumId) = await CreateLibraryOfGroupingVersion2Async();
        Dictionary<string, Guid> oldAlbums = await OldHitsAlbumsAsync();
        AlbumData data = await GiveAlbumDataAsync(oldAlbums["Sampler"], oldAlbums["Guest"], oldAlbums["Other"]);
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            // The clean-up fails when it removes the old albums.
            await db.Database.ExecuteSqlRawAsync(
                """
                CREATE FUNCTION fail_album_delete() RETURNS trigger LANGUAGE plpgsql
                    AS 'BEGIN RAISE EXCEPTION ''albums cannot be deleted''; END';
                CREATE TRIGGER fail_album_delete BEFORE DELETE ON albums
                    FOR EACH ROW EXECUTE FUNCTION fail_album_delete();
                """);
        }

        try
        {
            Func<Task> act = () => ScanAsync();

            await act.Should().ThrowAsync<DbException>();

            // The songs moved together with a record of their moves; the old albums keep their data until they go.
            await using WaveMpDbContext db = _database.CreateDbContext();
            (await db.AlbumMoves.CountAsync()).Should().Be(3);
            (await FavoritesAsync(db, data)).Select(favorite => favorite.AlbumId)
                .Should().BeEquivalentTo([oldAlbums["Sampler"], oldAlbums["Guest"], oldAlbums["Other"]]);
        }
        finally
        {
            await using WaveMpDbContext db = _database.CreateDbContext();
            await db.Database.ExecuteSqlRawAsync("DROP FUNCTION fail_album_delete() CASCADE");
        }

        await ScanAsync();

        Guid albumId = await ExpectRegroupedCompilationAsync(trackIds, unaffectedAlbumId);
        await ExpectAlbumDataAsync(albumId, data);
    }

    [Test]
    public async Task Scan_RegroupWithFailedCleanUp_CarriesTheArtistDataOverWhenTheNextScanFinishesIt()
    {
        TestTags tags = new() { Artist = "Band", Album = "Record" };
        await AudioAsync("Collection/Record/01.mp3", tags: tags with { Title = "One" });
        await AudioAsync("Collection/Record/02.mp3", tags: tags with { Title = "Two" });
        await ScanAsync();
        Dictionary<string, Guid> trackIds;
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            // As an older version of the album rules left it: the songs on an album of another key, whose album artist
            // was taken from the folder and has no song of its own.
            LibrarySeed seed = new();
            Artist collection = seed.Artist("Collection");
            await seed.SaveAsync(db);
            await db.Albums.ExecuteUpdateAsync(setters => setters
                .SetProperty(album => album.AlbumKey, "older rules")
                .SetProperty(album => album.AlbumArtistId, collection.Id));
            await db.AlbumArtistCredits.ExecuteDeleteAsync();
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO album_artist_credits (album_id, artist_id, position)
                SELECT id, {collection.Id}, 0 FROM albums
                """);
            await db.MediaSources.ExecuteUpdateAsync(setters =>
                setters.SetProperty(source => source.AlbumGroupingVersion, 2));
            trackIds = await db.Tracks.ToDictionaryAsync(track => track.Title, track => track.Id);
        }

        ArtistData data = await GiveArtistDataAsync("Collection");
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            // The clean-up fails when it removes the artists left empty.
            await db.Database.ExecuteSqlRawAsync(
                """
                CREATE FUNCTION fail_artist_delete() RETURNS trigger LANGUAGE plpgsql
                    AS 'BEGIN RAISE EXCEPTION ''artists cannot be deleted''; END';
                CREATE TRIGGER fail_artist_delete BEFORE DELETE ON artists
                    FOR EACH ROW EXECUTE FUNCTION fail_artist_delete();
                """);
        }

        try
        {
            Func<Task> act = () => ScanAsync();

            await act.Should().ThrowAsync<DbException>();

            // The songs moved together with a record of their moves; the old artist keeps its data until it goes.
            await using WaveMpDbContext db = _database.CreateDbContext();
            (await db.MediaSources.SingleAsync()).AlbumGroupingVersion.Should().Be(2);
            (await ArtistMovesAsync(db)).Should().Equal((data.OldArtistId, await ArtistIdAsync(db, "Band"), 2));
            (await ArtistFavoritesAsync(db, data.First, data.Second)).Select(favorite => favorite.ArtistId)
                .Should().Equal(data.OldArtistId, data.OldArtistId);
        }
        finally
        {
            await using WaveMpDbContext db = _database.CreateDbContext();
            await db.Database.ExecuteSqlRawAsync("DROP FUNCTION fail_artist_delete() CASCADE");
        }

        ScanResult result = await ScanAsync();

        result.Statistics.FilesUpdated.Should().Be(0);
        await ExpectArtistDataAsync("Band", data);
        await using WaveMpDbContext after = _database.CreateDbContext();
        Album album = await LoadAlbumAsync(after, "Record");
        (album.AlbumArtist!.Name, album.Tracks.Count).Should().Be(("Band", 2));
        (await after.Tracks.ToDictionaryAsync(track => track.Title, track => track.Id))
            .Should().BeEquivalentTo(trackIds);
        (await after.MediaSources.Select(source => source.AlbumGroupingVersion).ToListAsync())
            .Should().Equal(ScannerVersions.AlbumGrouping);
    }

    [Test]
    public async Task Rescan_FlaggedLibraryReadByAnOlderVersion_IsReadAgainAndFormsOneAlbum()
    {
        TestTags hits = new() { Album = "Hits", Compilation = "1" };
        await AudioAsync("Hits/01.mp3", tags: hits with { Title = "One", Artist = "A" });
        await AudioAsync("Hits/02.mp3", tags: hits with { Title = "Two", Artist = "B" });
        await ImageAsync("Hits/cover.jpg", 100, 100);
        await ScanAsync();

        // The library as a version before the compilation flag left it: neither flags nor the current grouping.
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            await db.MediaFiles
                .Where(file => file.Kind == MediaFileKind.Audio)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(file => file.MetadataVersion, 1)
                    .SetProperty(file => file.Tags.IsCompilation, false));
            await db.MediaSources.ExecuteUpdateAsync(setters =>
                setters.SetProperty(source => source.AlbumGroupingVersion, 2));
        }

        ScanResult result = await ScanAsync();

        result.Statistics.FilesUpdated.Should().Be(2);
        await using WaveMpDbContext after = _database.CreateDbContext();
        Album album = await LoadAlbumAsync(after, "Hits");
        (album.AlbumArtistId, album.Tracks.Count, album.IsCompilation).Should().Be(((Guid?)null, 2, true));
        album.Covers.Should().ContainSingle();
    }

    [Test]
    public async Task Rescan_FlaggedCompilationReadByVersion106_CarriesAlbumDataOverToTheNewAlbum()
    {
        Dictionary<string, Guid> oldAlbums = await CreateLibraryOfVersion106Async();
        AlbumData data = await GiveAlbumDataAsync(oldAlbums["Sampler"], oldAlbums["Guest"], oldAlbums["Other"]);

        ScanResult result = await ScanAsync();

        result.Statistics.FilesUpdated.Should().Be(4);
        Guid albumId;
        await using (WaveMpDbContext after = _database.CreateDbContext())
        {
            Album compilation = await LoadAlbumAsync(after, "Hits");
            (compilation.AlbumArtistId, compilation.Tracks.Count, compilation.IsCompilation)
                .Should().Be(((Guid?)null, 3, true));
            oldAlbums.Values.Should().NotContain(compilation.Id);
            albumId = compilation.Id;
        }

        await ExpectAlbumDataAsync(albumId, data);
    }

    [Test]
    public async Task Rescan_InterruptedUpgradeWithARefreshInBetween_CarriesTheAlbumDataOverToBothNewAlbums()
    {
        TestTags hits = new() { Album = "Hits", Compilation = "1" };
        await AudioAsync("One/Hits/01.mp3", tags: hits with { Title = "One", Artist = "A" });
        await AudioAsync("One/Hits/02.mp3", tags: hits with { Title = "Two", Artist = "B" });
        await AudioAsync("Two/Hits/01.mp3", tags: hits with { Title = "Three", Artist = "A" });
        await AudioAsync("Two/Hits/02.mp3", tags: hits with { Title = "Four", Artist = "C" });
        await AudioAsync(
            "Band/Record/01.mp3",
            tags: new TestTags { Title = "Five", Artist = "Band", Album = "Record" });
        await ScanAsync();

        // As version 1.0.106 left it: an album per artist and title, the one of artist A across both folders.
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            await db.MediaFiles.ExecuteUpdateAsync(setters =>
                setters.SetProperty(file => file.Tags.IsCompilation, false));
            await db.MediaSources.ExecuteUpdateAsync(setters =>
                setters.SetProperty(source => source.AlbumGroupingVersion, 0));
        }

        await ScanAsync();
        Dictionary<string, Guid> oldAlbums = await ReadByVersion106Async();
        oldAlbums.Keys.Should().BeEquivalentTo("A", "B", "C");
        LibrarySeed seed = new();
        User first = seed.User();
        User second = seed.User();
        var onlineCoverId = Guid.CreateVersion7();
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            await seed.SaveAsync(db);
            _users.AddRange([first.Id, second.Id]);
            db.Favorites.AddRange(
                AlbumFavorite(first, oldAlbums["A"], _day.AddDays(1)),
                AlbumFavorite(second, oldAlbums["B"], _day.AddDays(2)),
                AlbumFavorite(second, oldAlbums["C"], _day.AddDays(3)));
            db.OnlineCovers.Add(OnlineCoverOf(onlineCoverId, oldAlbums["A"]));
            await db.SaveChangesAsync();
            await SetAlbumAsync(db, oldAlbums["A"], _day.AddDays(-5));
            await SetAlbumAsync(db, oldAlbums["B"], _day.AddDays(-2));
            await SetAlbumAsync(db, oldAlbums["C"], _day.AddDays(-1));

            // The scan is interrupted when it writes the second folder.
            await db.Database.ExecuteSqlRawAsync(
                """
                CREATE FUNCTION fail_track_write() RETURNS trigger LANGUAGE plpgsql
                    AS 'BEGIN RAISE EXCEPTION ''songs cannot be written''; END';
                CREATE TRIGGER fail_track_write BEFORE UPDATE ON tracks
                    FOR EACH ROW WHEN (NEW.directory_path = 'Two/Hits') EXECUTE FUNCTION fail_track_write();
                """);
        }

        Guid firstAlbumId;
        try
        {
            Func<Task> act = () => ScanAsync();

            await act.Should().ThrowAsync<DbUpdateException>();
            await using (WaveMpDbContext db = _database.CreateDbContext())
            {
                // The first folder is written: its songs left the albums of A and B.
                firstAlbumId = (await AlbumOfFolderAsync(db, "One/Hits"))!.Value;
                oldAlbums.Values.Should().NotContain(firstAlbumId);
                (await db.Tracks
                        .Where(track => track.DirectoryPath == "Two/Hits")
                        .Select(track => track.AlbumId)
                        .ToListAsync())
                    .Should().BeEquivalentTo([oldAlbums["A"], oldAlbums["C"]]);
            }

            // Another writer removes the album of B, which has no songs left, before the scan is repeated.
            (await RefreshAsync("Band/Record", "Band/Record/01.mp3")).Should().BeTrue();

            await using (WaveMpDbContext db = _database.CreateDbContext())
            {
                (await db.Albums.AnyAsync(album => album.Id == oldAlbums["B"])).Should().BeFalse();
                (await db.Albums.AnyAsync(album => album.Id == oldAlbums["A"])).Should().BeTrue();
                (await FavoritesAsync(db, first, second)).Should().BeEquivalentTo([
                    (first.Id, oldAlbums["A"], _day.AddDays(1)),
                    (second.Id, firstAlbumId, _day.AddDays(2)),
                    (second.Id, oldAlbums["C"], _day.AddDays(3)),
                ]);
            }
        }
        finally
        {
            await using WaveMpDbContext db = _database.CreateDbContext();
            await db.Database.ExecuteSqlRawAsync("DROP FUNCTION fail_track_write() CASCADE");
        }

        ScanResult result = await ScanAsync();

        result.Statistics.FilesUpdated.Should().Be(2);
        await using WaveMpDbContext after = _database.CreateDbContext();
        Guid secondAlbumId = (await AlbumOfFolderAsync(after, "Two/Hits"))!.Value;
        (await AlbumOfFolderAsync(after, "One/Hits")).Should().Be(firstAlbumId);
        List<Album> albums = await after.Albums.Include(album => album.Tracks).ToListAsync();

        // Every loss is reported, not only the first one.
        using AssertionScope scope = new();
        albums.Select(album => (album.Id, album.Tracks.Count))
            .Should().Contain([(firstAlbumId, 2), (secondAlbumId, 2)]).And.HaveCount(3);

        // A split: the favorite and the rule of the album of A go to both new albums, its online cover to the one that
        // was added first.
        (await FavoritesAsync(after, first, second)).Should().BeEquivalentTo([
            (first.Id, firstAlbumId, _day.AddDays(1)),
            (first.Id, secondAlbumId, _day.AddDays(1)),
            (second.Id, firstAlbumId, _day.AddDays(2)),
            (second.Id, secondAlbumId, _day.AddDays(3)),
        ]);
        albums.Where(album => album.Id == firstAlbumId || album.Id == secondAlbumId)
            .Select(album => album.FirstSeenAt)
            .Should().BeEquivalentTo([_day.AddDays(-5), _day.AddDays(-5)]);
        (await after.OnlineCovers.Select(cover => new { cover.Id, cover.AlbumId }).ToListAsync())
            .Should().BeEquivalentTo([new { Id = onlineCoverId, AlbumId = (Guid?)firstAlbumId }]);
        (await after.AlbumMoves.CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task RefreshFolder_ChangedCompilationFlag_SplitsAndJoinsTheAlbum()
    {
        TestTags hits = new() { Album = "Hits" };
        TestTags flagged = hits with { Compilation = "1" };
        await AudioAsync("Hits/01.mp3", tags: flagged with { Title = "One", Artist = "A" });
        await AudioAsync("Hits/02.mp3", tags: flagged with { Title = "Two", Artist = "B" });
        await ScanAsync();

        await ChangeAudioAsync("Hits/01.mp3", hits with { Title = "One", Artist = "A" });
        await ChangeAudioAsync("Hits/02.mp3", hits with { Title = "Two", Artist = "B" });
        (await RefreshAsync("Hits", "Hits/01.mp3", "Hits/02.mp3")).Should().BeTrue();

        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            List<Album> albums = await db.Albums.Include(album => album.AlbumArtist).ToListAsync();
            albums.Select(album => (album.AlbumArtist!.Name, album.IsCompilation))
                .Should().BeEquivalentTo([("A", false), ("B", false)]);
        }

        await AudioAsync("Hits/01.mp3", tags: flagged with { Title = "One", Artist = "A" });
        await AudioAsync("Hits/02.mp3", tags: flagged with { Title = "Two", Artist = "B" });
        File.SetLastWriteTimeUtc(_media.Combine("Hits/01.mp3"), DateTime.UtcNow.AddMinutes(2));
        File.SetLastWriteTimeUtc(_media.Combine("Hits/02.mp3"), DateTime.UtcNow.AddMinutes(2));
        await ScanAsync();

        await using WaveMpDbContext after = _database.CreateDbContext();
        Album joined = await after.Albums.Include(album => album.Tracks).SingleAsync();
        (joined.AlbumArtistId, joined.Tracks.Count, joined.IsCompilation).Should().Be(((Guid?)null, 2, true));
    }

    [Test]
    public async Task Rescan_WithoutChanges_ReadsNothingAgain()
    {
        await AudioAsync("Band/Album/01 - One.mp3");
        await ImageAsync("Band/Album/cover.jpg", 100, 100);
        await ScanAsync();
        DateTimeOffset firstSeen = await FirstSeenAsync("01 - ONE");

        ScanResult second = await ScanAsync();

        second.Statistics.Should().BeEquivalentTo(new
        {
            FilesFound = 2,
            FilesUnchanged = 2,
            FilesAdded = 0,
            FilesUpdated = 0,
            FilesRemoved = 0,
            DirectoriesChanged = 0,
            TracksTotal = 1,
            AlbumsTotal = 1,
        });
        (await FirstSeenAsync("01 - ONE")).Should().Be(firstSeen);
    }

    [Test]
    public async Task Rescan_ChangedTags_UpdatesTheFileAndKeepsTheFirstSeenDate()
    {
        await AudioAsync("Band/Album/01 - One.mp3", tags: new TestTags { Title = "Before" });
        await ScanAsync();
        DateTimeOffset firstSeen = await FirstSeenAsync("01 - ONE");

        await AudioAsync("Band/Album/01 - One.mp3", tags: new TestTags { Title = "After" });
        File.SetLastWriteTimeUtc(_media.Combine("Band/Album/01 - One.mp3"), DateTime.UtcNow.AddMinutes(1));
        ScanResult result = await ScanAsync();

        result.Statistics.FilesUpdated.Should().Be(1);
        result.Statistics.TracksUpdated.Should().Be(1);
        await using WaveMpDbContext db = _database.CreateDbContext();
        Track track = await LoadTrackAsync(db, "01 - ONE");
        track.Title.Should().Be("After");
        track.FirstSeenAt.Should().Be(firstSeen);
    }

    [Test]
    public async Task Rescan_ChangedAlbumSpellingAndYear_UpdatesTheAlbum()
    {
        TestTags tags = new() { Artist = "Band", Album = "the album", Date = "2001" };
        await AudioAsync("Band/Album/01 - One.mp3", tags: tags with { Title = "One" });
        await AudioAsync("Band/Album/02 - Two.mp3", tags: tags with { Title = "Two" });
        await ScanAsync();
        Guid albumId;
        await using (WaveMpDbContext before = _database.CreateDbContext())
        {
            albumId = (await LoadAlbumAsync(before, "the album")).Id;
        }

        TestTags changed = tags with { Album = "The Album", Date = "2002" };
        await ChangeAudioAsync("Band/Album/01 - One.mp3", changed with { Title = "One" });
        await ChangeAudioAsync("Band/Album/02 - Two.mp3", changed with { Title = "Two" });
        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Album album = await LoadAlbumAsync(db, "The Album");
        album.Id.Should().Be(albumId, "only the spelling changed, so it is the same album");
        album.Year.Should().Be(2002);
        album.Tracks.Should().HaveCount(2);
    }

    [Test]
    public async Task Rescan_AlbumNameOfAllSongsChangedOutsideWaveMp_CarriesTheAlbumDataOverToTheNewAlbum()
    {
        TestTags tags = new() { Artist = "Band", Album = "Old Name" };
        await AudioAsync("Band/Record/01.mp3", tags: tags with { Title = "One" });
        await AudioAsync("Band/Record/02.mp3", tags: tags with { Title = "Two" });
        await ScanAsync();
        Guid oldId;
        await using (WaveMpDbContext before = _database.CreateDbContext())
        {
            oldId = (await LoadAlbumAsync(before, "Old Name")).Id;
        }

        AlbumData data = await GiveAlbumDataAsync(oldId, oldId, oldId);

        await ChangeAudioAsync("Band/Record/01.mp3", tags with { Title = "One", Album = "New Name" });
        await ChangeAudioAsync("Band/Record/02.mp3", tags with { Title = "Two", Album = "New Name" });
        await ScanAsync();

        Guid albumId;
        await using (WaveMpDbContext after = _database.CreateDbContext())
        {
            Album album = await after.Albums.Include(item => item.Tracks).SingleAsync();
            (album.Title, album.Tracks.Count).Should().Be(("New Name", 2));
            album.Id.Should().NotBe(oldId);
            albumId = album.Id;
        }

        await ExpectAlbumDataAsync(albumId, data);
    }

    [Test]
    public async Task Rescan_ArtistNameOfAllSongsChangedOutsideWaveMp_CarriesTheArtistDataOverToTheNewArtist()
    {
        TestTags tags = new() { Artist = "Band", Album = "Record" };
        await AudioAsync("Band/Record/01.mp3", tags: tags with { Title = "One" });
        await AudioAsync("Band/Record/02.mp3", tags: tags with { Title = "Two" });
        await ScanAsync();
        ArtistData data = await GiveArtistDataAsync("Band");

        await ChangeAudioAsync("Band/Record/01.mp3", tags with { Title = "One", Artist = "The Band" });
        await ChangeAudioAsync("Band/Record/02.mp3", tags with { Title = "Two", Artist = "The Band" });
        await ScanAsync();

        await ExpectArtistDataAsync("The Band", data);
    }

    [Test]
    public async Task Rescan_AlbumArtistOfACompilationRenamedOutsideWaveMp_CarriesTheArtistDataOverToTheNewArtist()
    {
        // The album artist has no song of its own: it belongs to the songs only as album artist.
        TestTags hits = new() { Album = "Hits", AlbumArtist = "V.A." };
        await AudioAsync("Hits/01.mp3", tags: hits with { Title = "One", Artist = "A" });
        await AudioAsync("Hits/02.mp3", tags: hits with { Title = "Two", Artist = "B" });
        await ScanAsync();
        ArtistData data = await GiveArtistDataAsync("V.A.");
        Dictionary<string, Guid> artistsBefore;
        await using (WaveMpDbContext before = _database.CreateDbContext())
        {
            artistsBefore = await before.Artists.ToDictionaryAsync(artist => artist.Name, artist => artist.Id);
        }

        TestTags renamed = hits with { AlbumArtist = "Various Artists" };
        await ChangeAudioAsync("Hits/01.mp3", renamed with { Title = "One", Artist = "A" });
        await ChangeAudioAsync("Hits/02.mp3", renamed with { Title = "Two", Artist = "B" });
        await ScanAsync();

        await ExpectArtistDataAsync("Various Artists", data);
        await using WaveMpDbContext after = _database.CreateDbContext();
        Album album = await LoadAlbumAsync(after, "Hits");
        (album.AlbumArtist!.Name, album.Tracks.Count).Should().Be(("Various Artists", 2));
        (await after.Artists.Where(artist => artist.Name == "A" || artist.Name == "B").Select(artist => artist.Id)
                .ToListAsync())
            .Should().BeEquivalentTo([artistsBefore["A"], artistsBefore["B"]]);
    }

    [Test]
    public async Task Rescan_FeaturedArtistAddedWhileTheAlbumArtistStays_CarriesNothingSinceTheOldArtistKeepsTheSongs()
    {
        TestTags tags = new() { Artist = "Band", AlbumArtist = "Band", Album = "Record" };
        await AudioAsync("Band/Record/01.mp3", tags: tags with { Title = "One" });
        await AudioAsync("Band/Record/02.mp3", tags: tags with { Title = "Two" });
        await ScanAsync();
        ArtistData data = await GiveArtistDataAsync("Band");

        TestTags featuring = tags with { Artist = "Band feat. Guest" };
        await ChangeAudioAsync("Band/Record/01.mp3", featuring with { Title = "One" });
        await ChangeAudioAsync("Band/Record/02.mp3", featuring with { Title = "Two" });
        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        using AssertionScope scope = new();
        Album album = await LoadAlbumAsync(db, "Record");
        (album.AlbumArtistId, album.Tracks.Count).Should().Be((data.OldArtistId, 2));
        album.Tracks.Select(track => track.ArtistId).Distinct().Should().Equal(data.OldArtistId);
        (await db.TrackArtistCredits.Where(credit => credit.Role == ArtistRole.Featured)
                .Select(credit => credit.ArtistId)
                .Distinct()
                .ToListAsync())
            .Should().Equal(await ArtistIdAsync(db, "Guest"));
        (await db.Artists.SingleAsync(artist => artist.Id == data.OldArtistId)).FirstSeenAt
            .Should().Be(_day.AddDays(-5));
        (await ArtistFavoritesAsync(db, data.First, data.Second)).Should().BeEquivalentTo([
            (data.First.Id, data.OldArtistId, _day.AddDays(1)),
            (data.Second.Id, data.OldArtistId, _day.AddDays(2)),
        ]);
        (await SourceOfPlaybackAsync(db, data.Second)).Should().Be(data.OldArtistId);
        (await ArtistMovesAsync(db)).Should().BeEmpty();
    }

    [Test]
    public async Task Rescan_TwoArtistsMergedIntoAThird_GivesItTheUnionOfTheirDataWithTheEarliestTimes()
    {
        await AudioAsync("Music/Record/01.mp3", tags: new TestTags { Title = "One", Artist = "Duo", Album = "Record" });
        await AudioAsync("Music/Record/02.mp3", tags: new TestTags { Title = "Two", Artist = "Duo", Album = "Record" });
        await AudioAsync(
            "Music/Live/01.mp3",
            tags: new TestTags { Title = "Three", Artist = "The Duo", Album = "Live" });
        await AudioAsync(
            "Music/Best/01.mp3",
            tags: new TestTags { Title = "Four", Artist = "Duo Project", Album = "Best" });
        await ScanAsync();
        LibrarySeed seed = new();
        User first = seed.User();
        User second = seed.User();
        Guid duo;
        Guid theDuo;
        Guid project;
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            await seed.SaveAsync(db);
            _users.AddRange([first.Id, second.Id]);
            duo = await ArtistIdAsync(db, "Duo");
            theDuo = await ArtistIdAsync(db, "The Duo");
            project = await ArtistIdAsync(db, "Duo Project");
            db.Favorites.AddRange(
                ArtistFavorite(first, duo, _day.AddDays(3)),
                ArtistFavorite(first, theDuo, _day.AddDays(1)),
                ArtistFavorite(second, duo, _day.AddDays(2)),
                ArtistFavorite(second, project, _day.AddDays(4)));
            db.PlaybackStates.Add(PlaybackStateOf(second, PlaybackSourceKind.Artist, duo));
            await db.SaveChangesAsync();
            await SetArtistFirstSeenAsync(db, duo, _day.AddDays(-2));
            await SetArtistFirstSeenAsync(db, theDuo, _day.AddDays(-5));
            await SetArtistFirstSeenAsync(db, project, _day.AddDays(-1));
        }

        await ChangeAudioAsync(
            "Music/Record/01.mp3",
            new TestTags { Title = "One", Artist = "Duo Project", Album = "Record" });
        await ChangeAudioAsync(
            "Music/Record/02.mp3",
            new TestTags { Title = "Two", Artist = "Duo Project", Album = "Record" });
        await ChangeAudioAsync(
            "Music/Live/01.mp3",
            new TestTags { Title = "Three", Artist = "Duo Project", Album = "Live" });
        await ScanAsync();

        await using WaveMpDbContext after = _database.CreateDbContext();
        using AssertionScope scope = new();
        (await after.Artists.Select(artist => artist.Id).ToListAsync()).Should().Equal(project);
        (await after.Artists.SingleAsync()).FirstSeenAt.Should().Be(_day.AddDays(-5));
        (await ArtistFavoritesAsync(after, first, second)).Should().BeEquivalentTo([
            (first.Id, project, _day.AddDays(1)),
            (second.Id, project, _day.AddDays(2)),
        ]);
        (await SourceOfPlaybackAsync(after, second)).Should().Be(project);
        (await ArtistMovesAsync(after)).Should().BeEmpty();
    }

    [Test]
    public async Task Rescan_ArtistSplitIntoTwo_GivesBothItsDataAndThePlayerToTheOneWithMostSongs()
    {
        TestTags tags = new() { Artist = "Duo", Album = "Record" };
        await AudioAsync("Music/Record/01.mp3", tags: tags with { Title = "One" });
        await AudioAsync("Music/Record/02.mp3", tags: tags with { Title = "Two" });
        await AudioAsync("Music/Record/03.mp3", tags: tags with { Title = "Three" });
        await AudioAsync("Music/Solo/01.mp3", tags: new TestTags { Title = "Four", Artist = "Bob", Album = "Solo" });
        await ScanAsync();
        ArtistData data = await GiveArtistDataAsync("Duo");
        Guid bob;
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            // The second profile marked Bob later than the duo: the earlier time counts.
            bob = await ArtistIdAsync(db, "Bob");
            db.Favorites.Add(ArtistFavorite(data.Second, bob, _day.AddDays(3)));
            await db.SaveChangesAsync();
        }

        // Bob takes one song, which is written first; Alice takes two.
        await ChangeAudioAsync("Music/Record/01.mp3", tags with { Title = "One", Artist = "Bob" });
        await ChangeAudioAsync("Music/Record/02.mp3", tags with { Title = "Two", Artist = "Alice" });
        await ChangeAudioAsync("Music/Record/03.mp3", tags with { Title = "Three", Artist = "Alice" });
        await ScanAsync();

        await using WaveMpDbContext after = _database.CreateDbContext();
        using AssertionScope scope = new();
        Dictionary<string, Artist> artists = await after.Artists.ToDictionaryAsync(artist => artist.Name);
        artists.Keys.Should().BeEquivalentTo("Alice", "Bob");
        Guid alice = artists["Alice"].Id;
        artists["Bob"].Id.Should().Be(bob);
        artists.Values.Select(artist => artist.FirstSeenAt).Should().AllBeEquivalentTo(_day.AddDays(-5));
        (await ArtistFavoritesAsync(after, data.First, data.Second)).Should().BeEquivalentTo([
            (data.First.Id, alice, _day.AddDays(1)),
            (data.First.Id, bob, _day.AddDays(1)),
            (data.Second.Id, alice, _day.AddDays(2)),
            (data.Second.Id, bob, _day.AddDays(2)),
        ]);
        (await SourceOfPlaybackAsync(after, data.Second)).Should().Be(alice);
        (await ArtistMovesAsync(after)).Should().BeEmpty();
    }

    [Test]
    public async Task Rescan_InterruptedWithARefreshInBetween_CarriesTheArtistDataOverOnceTheRepeatedScanFinishes()
    {
        TestTags record = new() { Artist = "Band", Album = "Record" };
        TestTags live = new() { Artist = "Band", Album = "Live" };
        TestTags other = new() { Artist = "Other", Album = "Album" };
        await AudioAsync("One/Record/01.mp3", tags: record with { Title = "One" });
        await AudioAsync("One/Record/02.mp3", tags: record with { Title = "Two" });
        await AudioAsync("Two/Live/01.mp3", tags: live with { Title = "Three" });
        await AudioAsync("Other/Album/01.mp3", tags: other with { Title = "Four" });
        await ScanAsync();
        ArtistData data = await GiveArtistDataAsync("Band");
        await ChangeAudioAsync("One/Record/01.mp3", record with { Title = "One", Artist = "The Band" });
        await ChangeAudioAsync("One/Record/02.mp3", record with { Title = "Two", Artist = "The Band" });
        await ChangeAudioAsync("Two/Live/01.mp3", live with { Title = "Three", Artist = "The Band" });
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            // The scan is interrupted when it writes the second folder.
            await db.Database.ExecuteSqlRawAsync(
                """
                CREATE FUNCTION fail_track_write() RETURNS trigger LANGUAGE plpgsql
                    AS 'BEGIN RAISE EXCEPTION ''songs cannot be written''; END';
                CREATE TRIGGER fail_track_write BEFORE UPDATE ON tracks
                    FOR EACH ROW WHEN (NEW.directory_path = 'Two/Live') EXECUTE FUNCTION fail_track_write();
                """);
        }

        try
        {
            Func<Task> act = () => ScanAsync();

            await act.Should().ThrowAsync<DbUpdateException>();
            await using (WaveMpDbContext db = _database.CreateDbContext())
            {
                // The first folder is written with the record of its moves; the old artist keeps a song.
                Guid newId = await ArtistIdAsync(db, "The Band");
                (await db.Tracks.Where(track => track.DirectoryPath == "One/Record").Select(track => track.ArtistId)
                        .Distinct().ToListAsync())
                    .Should().Equal(newId);
                (await ArtistMovesAsync(db)).Should().Equal((data.OldArtistId, newId, 2));
            }

            // Another writer cleans up before the scan is repeated: the old artist still has a song and keeps its data.
            await ChangeAudioAsync("Other/Album/01.mp3", other with { Title = "Five" });
            (await RefreshAsync("Other/Album", "Other/Album/01.mp3")).Should().BeTrue();

            await using (WaveMpDbContext db = _database.CreateDbContext())
            {
                (await ArtistFavoritesAsync(db, data.First, data.Second)).Select(favorite => favorite.ArtistId)
                    .Should().Equal(data.OldArtistId, data.OldArtistId);
                (await SourceOfPlaybackAsync(db, data.Second)).Should().Be(data.OldArtistId);
                (await ArtistMovesAsync(db)).Select(move => move.TrackCount).Should().Equal(2);
            }
        }
        finally
        {
            await using WaveMpDbContext db = _database.CreateDbContext();
            await db.Database.ExecuteSqlRawAsync("DROP FUNCTION fail_track_write() CASCADE");
        }

        ScanResult result = await ScanAsync();

        result.Statistics.FilesUpdated.Should().Be(1);
        await ExpectArtistDataAsync("The Band", data);
    }

    [Test]
    public async Task Rescan_RepeatedWhileTheOldArtistKeepsASong_RecordsNothingNewAndCarriesOnceItIsEmpty()
    {
        TestTags tags = new() { Artist = "Band", Album = "Record" };
        await AudioAsync("Band/Record/01.mp3", tags: tags with { Title = "One" });
        await AudioAsync("Band/Record/02.mp3", tags: tags with { Title = "Two" });
        await ScanAsync();
        ArtistData data = await GiveArtistDataAsync("Band");
        await ChangeAudioAsync("Band/Record/01.mp3", tags with { Title = "One", Artist = "The Band" });
        await ScanAsync();

        // Read again without change and with all files read again: the song is at the new artist already.
        await ScanAsync();
        DateTime later = DateTime.UtcNow.AddMinutes(2);
        File.SetLastWriteTimeUtc(_media.Combine("Band/Record/01.mp3"), later);
        File.SetLastWriteTimeUtc(_media.Combine("Band/Record/02.mp3"), later);
        ScanResult again = await ScanAsync();

        again.Statistics.FilesUpdated.Should().Be(2);
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            Guid newId = await ArtistIdAsync(db, "The Band");
            (await ArtistMovesAsync(db)).Should().Equal((data.OldArtistId, newId, 1));
            (await ArtistFavoritesAsync(db, data.First, data.Second)).Select(favorite => favorite.ArtistId)
                .Should().Equal(data.OldArtistId, data.OldArtistId);
        }

        await ChangeAudioAsync("Band/Record/02.mp3", tags with { Title = "Two", Artist = "The Band" });
        File.SetLastWriteTimeUtc(_media.Combine("Band/Record/02.mp3"), later.AddMinutes(1));
        await ScanAsync();
        await ExpectArtistDataAsync("The Band", data);

        await ScanAsync();

        await ExpectArtistDataAsync("The Band", data);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Rescan_RenamedFolderThatNamesTheArtist_CarriesTheArtistDataOverToTheNewArtist(bool partial)
    {
        // Files without tags: the artist comes from the name of the folder.
        await AudioAsync("Artst/Album/01 - One.mp3");
        await AudioAsync("Artst/Album/02 - Two.mp3");
        await ScanAsync();
        ArtistData data = await GiveArtistDataAsync("Artst");

        Directory.Move(_media.Combine("Artst"), _media.Combine("Artist"));
        ScanScope? scope = partial ? ScanScope.Of(MediaSource.DefaultId, ["Artst", "Artist"]) : null;
        await ScanAsync(scope);

        await ExpectArtistDataAsync("Artist", data);
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.Tracks.Select(track => track.DirectoryPath).Distinct().ToListAsync()).Should().Equal("Artist/Album");
    }

    [Test]
    public async Task Rescan_DeletedFolderThatNamesTheArtistFoundTwiceElsewhere_CarriesTheArtistDataOverByItsFiles()
    {
        // A song found twice is two new songs; its artist is followed through the files of the deleted folder.
        await AudioAsync("Artst/Album/01 - One.mp3");
        await ScanAsync();
        ArtistData data = await GiveArtistDataAsync("Artst");

        CopyMedia("Artst/Album/01 - One.mp3", "Artist/Album/01 - One.mp3");
        CopyMedia("Artst/Album/01 - One.mp3", "Artist/Album 2/01 - One.mp3");
        Directory.Delete(_media.Combine("Artst"), true);
        ScanResult result = await ScanAsync();

        (result.Statistics.TracksAdded, result.Statistics.TracksRemoved).Should().Be((2, 1));
        await ExpectArtistDataAsync("Artist", data);
    }

    [TestCase("Hits 2020", false)]
    [TestCase("Hits 2020", true)]
    [TestCase("Sampler/Hits", false)]
    [TestCase("Sampler/Hits", true)]
    public async Task Rescan_RenamedOrMovedFolderOfACompilation_CarriesTheAlbumDataOverToTheNewAlbum(
        string newFolder,
        bool partial)
    {
        // A flagged compilation without album artist is identified by its folder, so its folder gives a new album.
        TestTags hits = new() { Album = "Hits", Compilation = "1" };
        await AudioAsync("Hits/01.mp3", tags: hits with { Title = "One", Artist = "A" });
        await AudioAsync("Hits/02.mp3", tags: hits with { Title = "Two", Artist = "B" });
        await ImageAsync("Hits/cover.jpg", 100, 100);
        await ScanAsync();
        Guid oldId;
        Dictionary<string, Guid> trackIds;
        await using (WaveMpDbContext before = _database.CreateDbContext())
        {
            oldId = (await AlbumOfFolderAsync(before, "Hits"))!.Value;
            trackIds = await before.Tracks.ToDictionaryAsync(track => track.Title, track => track.Id);
        }

        AlbumData data = await GiveAlbumDataAsync(oldId, oldId, oldId);
        Directory.CreateDirectory(Path.GetDirectoryName(_media.Combine(newFolder))!);
        Directory.Move(_media.Combine("Hits"), _media.Combine(newFolder));

        ScanScope? scope = partial ? ScanScope.Of(MediaSource.DefaultId, ["Hits", newFolder.Split('/')[0]]) : null;
        ScanResult result = await ScanAsync(scope);

        // The songs are kept at their new place and take the data of their album along to the new album.
        (result.Statistics.TracksAdded, result.Statistics.TracksRemoved).Should().Be((0, 0));
        Guid albumId;
        await using (WaveMpDbContext after = _database.CreateDbContext())
        {
            (await after.Tracks.ToDictionaryAsync(track => track.Title, track => track.Id))
                .Should().BeEquivalentTo(trackIds);
            albumId = (await AlbumOfFolderAsync(after, newFolder))!.Value;
            Album album = await after.Albums
                .Include(item => item.Tracks)
                .Include(item => item.Covers)
                .SingleAsync();
            (album.Id, album.Title, album.AlbumArtistId, album.IsCompilation, album.Tracks.Count)
                .Should().Be((albumId, "Hits", (Guid?)null, true, 2));
            album.Id.Should().NotBe(oldId);
            album.Covers.Should().ContainSingle();
        }

        await ExpectAlbumDataAsync(albumId, data);
    }

    [TestCase("Band/Record (Remaster)", false)]
    [TestCase("Band/Record (Remaster)", true)]
    [TestCase("Archive/Band/Record", false)]
    [TestCase("Archive/Band/Record", true)]
    public async Task Rescan_RenamedOrMovedFolder_KeepsTheSongsWithAllTheirData(string newFolder, bool partial)
    {
        await CreateSongsWithDataAsync("Band/Record");
        await ScanAsync();
        SongData data = await GiveSongDataAsync("Band/Record");

        Directory.CreateDirectory(Path.GetDirectoryName(_media.Combine(newFolder))!);
        Directory.Move(_media.Combine("Band/Record"), _media.Combine(newFolder));
        ScanScope? scope = partial ? ScanScope.Of(MediaSource.DefaultId, ["Band/Record", newFolder]) : null;
        ScanResult result = await ScanAsync(scope);

        await ExpectSongDataAsync(result, data, newFolder, "Song");
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Rescan_RenamedOrMovedFolder_TheReplacedPicturesAndLyricsFollowItsSongsAndItsAlbum(bool partial)
    {
        // WMP-218: the copies are found by the place of the replaced file.
        await CreateSongsWithDataAsync("Band/Record");
        await ScanAsync();
        await ClearReplacedFilesAsync();
        Guid lyrics = await AddReplacedLyricsAsync("Band/Record", "Song.lrc");
        Guid songCover = await AddReplacedPictureAsync("Band/Record", "song.png");
        Guid albumCover = await AddReplacedPictureAsync("Band/Record", "cover.png");
        Guid elsewhere = await AddReplacedLyricsAsync("Mix", "Song.lrc");

        Directory.CreateDirectory(_media.Combine("Archive/Band"));
        Directory.Move(_media.Combine("Band/Record"), _media.Combine("Archive/Band/Record"));
        await ScanAsync(partial ? ScanScope.Of(MediaSource.DefaultId, ["Band/Record", "Archive/Band/Record"]) : null);

        (await ReplacedPlacesAsync()).Should().BeEquivalentTo(new Dictionary<Guid, string>
        {
            [lyrics] = "Archive/Band/Record/Song.lrc",
            [songCover] = "Archive/Band/Record/Song.png",
            [albumCover] = "Archive/Band/Record/cover.png",
            [elsewhere] = "Mix/Song.lrc",
        });
    }

    [Test]
    public async Task Rescan_RenamedFilesOfASong_TheReplacedPicturesAndLyricsOfTheSongFollowIt()
    {
        await CreateSongsWithDataAsync("Band/Record");
        await ScanAsync();
        await ClearReplacedFilesAsync();
        Guid lyrics = await AddReplacedLyricsAsync("Band/Record", "Song.lrc");
        Guid albumCover = await AddReplacedPictureAsync("Band/Record", "cover.png");
        Guid other = await AddReplacedLyricsAsync("Band/Record", "Other.lrc");

        foreach (string extension in new[] { "mp3", "flac", "jpg" })
        {
            File.Move(
                _media.Combine($"Band/Record/Song.{extension}"),
                _media.Combine($"Band/Record/Track.{extension}"));
        }

        await ScanAsync();

        (await ReplacedPlacesAsync()).Should().BeEquivalentTo(new Dictionary<Guid, string>
        {
            [lyrics] = "Band/Record/Track.lrc",
            [albumCover] = "Band/Record/cover.png",
            [other] = "Band/Record/Other.lrc",
        });
    }

    [Test]
    public async Task Rescan_RenamedFilesOfASong_KeepTheSongWithAllItsDataAndTheFileSelectionFollows()
    {
        await CreateSongsWithDataAsync("Band/Record");
        await ScanAsync();
        SongData data = await GiveSongDataAsync("Band/Record");

        foreach (string extension in new[] { "mp3", "flac", "jpg" })
        {
            File.Move(
                _media.Combine($"Band/Record/Song.{extension}"),
                _media.Combine($"Band/Record/Track.{extension}"));
        }

        ScanResult result = await ScanAsync();

        await ExpectSongDataAsync(result, data, "Band/Record", "Track");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Rescan_SongMovedOutOfAFolderThatStays_KeepsTheSongWhicheverFolderIsWrittenFirst(
        bool oldFolderFirst)
    {
        string newFolder = oldFolderFirst ? "Zoo/Record" : "Archive/Record";
        await CreateSongsWithDataAsync("Band/Record");
        await ScanAsync();
        SongData data = await GiveSongDataAsync("Band/Record");

        // The old folder keeps the song Other, so it is written like the new one, before or after it.
        MoveSong("Band/Record", newFolder);
        ScanResult result = await ScanAsync();

        await ExpectSongDataAsync(result, data, newFolder, "Song", otherFolder: "Band/Record");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Rescan_MoveInterruptedAfterTheFirstFolder_KeepsTheSongWhenTheScanIsRepeated(bool oldFolderFirst)
    {
        string newFolder = oldFolderFirst ? "Zoo/Record" : "Archive/Record";
        await CreateSongsWithDataAsync("Band/Record");
        await ScanAsync();
        SongData data = await GiveSongDataAsync("Band/Record");
        MoveSong("Band/Record", newFolder);

        using CancellationTokenSource cancellation = new();
        CancelAfterFirstFolder tracker = new(cancellation);
        await using (ServiceProvider services = CreateServices(
            _media.Path,
            collection => collection.AddSingleton<IScanProgressTracker>(tracker)))
        {
            Func<Task> act = () => ScanAsync(services: services, cancellationToken: cancellation.Token);

            await act.Should().ThrowAsync<OperationCanceledException>();
        }

        tracker.DirectoriesProcessed.Should().Be(1);
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            Track song = await db.Tracks.Include(track => track.Files).SingleAsync(track => track.Id == data.SongId);
            if (oldFolderFirst)
            {
                // The old folder is written, but the song waits there with its files for the new folder.
                song.DirectoryPath.Should().Be("Band/Record");
                song.Files.Select(file => file.RelativePath).Should().BeEquivalentTo(
                    "Band/Record/Song.mp3",
                    "Band/Record/Song.flac",
                    "Band/Record/Song.jpg");
            }
            else
            {
                // The new folder is written and has the song with all its files already.
                song.DirectoryPath.Should().Be(newFolder);
                (await db.MediaFiles.CountAsync(file => file.DirectoryPath == "Band/Record")).Should().Be(1);
            }
        }

        ScanResult result = await ScanAsync();

        await ExpectSongDataAsync(result, data, newFolder, "Song", otherFolder: "Band/Record");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Rescan_RenamedFolderWhileTheAlbumsAreFormedAgain_KeepsTheSongsAndTheDataOfTheirAlbums(
        bool readByVersion106)
    {
        Dictionary<string, Guid> oldAlbums;
        if (readByVersion106)
        {
            oldAlbums = await CreateLibraryOfVersion106Async();
        }
        else
        {
            await CreateLibraryOfGroupingVersion2Async();
            oldAlbums = await OldHitsAlbumsAsync();
        }

        AlbumData albumData = await GiveAlbumDataAsync(oldAlbums["Sampler"], oldAlbums["Guest"], oldAlbums["Other"]);
        Dictionary<string, Guid> trackIds;
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            trackIds = await db.Tracks.ToDictionaryAsync(track => track.Title, track => track.Id);
            Track two = await db.Tracks.AsNoTracking().SingleAsync(track => track.Title == "Two");
            LibrarySeed seed = new();
            User listener = seed.User();
            seed.Favorite(listener, two, _day.AddDays(1));
            seed.Rating(listener, two, 4);
            seed.Play(listener, two, _day.AddDays(2));
            await seed.SaveAsync(db);
            _users.Add(listener.Id);
        }

        Directory.Move(_media.Combine("Sampler/Hits"), _media.Combine("Sampler/Hits 2020"));
        ScanResult result = await ScanAsync();

        (result.Statistics.TracksAdded, result.Statistics.TracksRemoved).Should().Be((0, 0));
        Guid albumId;
        await using (WaveMpDbContext after = _database.CreateDbContext())
        {
            (await after.Tracks.ToDictionaryAsync(track => track.Title, track => track.Id))
                .Should().BeEquivalentTo(trackIds);
            Album compilation = await LoadAlbumAsync(after, "Hits");
            (compilation.AlbumArtistId, compilation.Tracks.Count, compilation.IsCompilation)
                .Should().Be(((Guid?)null, 3, true));
            compilation.Tracks.Select(track => track.DirectoryPath).Distinct().Should().Equal("Sampler/Hits 2020");
            compilation.Covers.Should().ContainSingle()
                .Which.MediaFile!.RelativePath.Should().Be("Sampler/Hits 2020/cover.jpg");
            oldAlbums.Values.Should().NotContain(compilation.Id);
            (await after.MediaSources.Select(source => source.AlbumGroupingVersion).ToListAsync())
                .Should().Equal(ScannerVersions.AlbumGrouping);
            (await after.Favorites.CountAsync(favorite => favorite.TrackId == trackIds["Two"])).Should().Be(1);
            (await after.TrackRatings.CountAsync(rating => rating.TrackId == trackIds["Two"])).Should().Be(1);
            (await after.PlayHistory.CountAsync(play => play.TrackId == trackIds["Two"])).Should().Be(1);
            albumId = compilation.Id;
        }

        await ExpectAlbumDataAsync(albumId, albumData);
    }

    [Test]
    public async Task Rescan_MovedSongFoundTwice_IsTwoNewSongsAndTheDataOfTheOldSongGoesAsBefore()
    {
        await AudioAsync("Band/Record/Song.mp3", tags: new TestTags { Title = "Song", Artist = "Band" });
        await ScanAsync();
        (User user, Guid oldId) = await GiveSimpleSongDataAsync();

        CopyMedia("Band/Record/Song.mp3", "One/Song.mp3");
        CopyMedia("Band/Record/Song.mp3", "Two/Song.mp3");
        Directory.Delete(_media.Combine("Band"), true);
        ScanResult result = await ScanAsync();

        (result.Statistics.TracksAdded, result.Statistics.TracksRemoved).Should().Be((2, 1));
        await ExpectNewSongsWithoutDataAsync(user, oldId, "One", "Two");
    }

    [Test]
    public async Task Rescan_TwoVanishedCopiesOfASongFoundOnce_IsANewSongAndTheDataOfTheOldSongsGoesAsBefore()
    {
        await AudioAsync("One/Song.mp3", tags: new TestTags { Title = "Song", Artist = "Band" });
        CopyMedia("One/Song.mp3", "Two/Song.mp3");
        await ScanAsync();
        (User user, Guid oldId) = await GiveSimpleSongDataAsync("One");

        CopyMedia("One/Song.mp3", "Three/Song.mp3");
        Directory.Delete(_media.Combine("One"), true);
        Directory.Delete(_media.Combine("Two"), true);
        ScanResult result = await ScanAsync();

        (result.Statistics.TracksAdded, result.Statistics.TracksRemoved).Should().Be((1, 2));
        await ExpectNewSongsWithoutDataAsync(user, oldId, "Three");
    }

    [Test]
    public async Task Rescan_MovedSongWithOtherTags_IsANewSongAndTheDataOfTheOldSongGoesAsBefore()
    {
        await AudioAsync("Band/Record/Song.mp3", tags: new TestTags { Title = "Song A", Artist = "Band" });
        await ScanAsync();
        (User user, Guid oldId) = await GiveSimpleSongDataAsync();

        await AudioAsync("Archive/Record/Song.mp3", tags: new TestTags { Title = "Song B", Artist = "Band" });
        long oldSize = new FileInfo(_media.Combine("Band/Record/Song.mp3")).Length;
        Directory.Delete(_media.Combine("Band"), true);
        ScanResult result = await ScanAsync();

        // Same size, kind and name: the move is planned, and only the tags read from the new file tell it apart.
        new FileInfo(_media.Combine("Archive/Record/Song.mp3")).Length.Should().Be(oldSize);
        (result.Statistics.TracksAdded, result.Statistics.TracksRemoved).Should().Be((1, 1));
        await ExpectNewSongsWithoutDataAsync(user, oldId, "Archive/Record");
    }

    [Test]
    public async Task Rescan_RenamedFolderOfALargeLibrary_KeepsAllSongsWithoutAQueryPerSong()
    {
        const int Folders = 4;
        const int SongsPerFolder = 8;
        using (TemporaryDirectory template = new())
        {
            string song = template.Combine("song.mp3");
            await TestMediaGenerator.CreateAudioAsync(
                song,
                AudioFormat.Mp3,
                new TestTags { Title = "Song", Artist = "Band", Album = "Record" });
            for (int folder = 1; folder <= Folders; folder++)
            {
                Directory.CreateDirectory(_media.Combine($"Library/Folder {folder}"));
                for (int number = 1; number <= SongsPerFolder; number++)
                {
                    File.Copy(song, _media.Combine($"Library/Folder {folder}/Song {folder}-{number}.mp3"));
                }
            }
        }

        CommandCounter commands = new();
        await using ServiceProvider services = CreateServices(
            _media.Path,
            collection => collection.AddLogging(logging => logging.AddProvider(commands)));
        ScanResult fresh = await ScanAsync(services: services);
        int freshCommands = commands.Count;
        fresh.Statistics.TracksAdded.Should().Be(Folders * SongsPerFolder);
        Dictionary<string, Guid> trackIds;
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            trackIds = await db.Tracks.ToDictionaryAsync(
                track => track.DirectoryPath[track.DirectoryPath.IndexOf('/')..] + "/" + track.BaseName,
                track => track.Id);
        }

        Directory.Move(_media.Combine("Library"), _media.Combine("Collection"));
        commands.Reset();
        ScanResult moved = await ScanAsync(services: services);
        int movedCommands = commands.Count;

        (moved.Statistics.TracksAdded, moved.Statistics.TracksRemoved, moved.Statistics.TracksUpdated)
            .Should().Be((0, 0, Folders * SongsPerFolder));
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            (await db.Tracks.ToDictionaryAsync(
                    track => track.DirectoryPath[track.DirectoryPath.IndexOf('/')..] + "/" + track.BaseName,
                    track => track.Id))
                .Should().BeEquivalentTo(trackIds);
            (await db.Tracks.CountAsync(track => track.DirectoryPath.StartsWith("Collection/")))
                .Should().Be(Folders * SongsPerFolder);
        }

        // A few queries per folder more than a first scan of the same folders, never one per song.
        (movedCommands - freshCommands).Should().BeLessThanOrEqualTo(
            (3 * Folders) + 5,
            $"the first scan took {freshCommands} commands and the scan after the move {movedCommands}");
    }

    [Test]
    public async Task Rescan_FolderWithoutYear_KeepsTheYearOfTheAlbum()
    {
        await AudioAsync("Band/Album/01 - One.mp3", tags: new TestTags { Artist = "Band", Album = "A", Date = "2001" });
        await ScanAsync();

        await ChangeAudioAsync("Band/Album/01 - One.mp3", new TestTags { Artist = "Band", Album = "A" });
        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        (await LoadAlbumAsync(db, "A")).Year.Should().Be(2001);
    }

    [Test]
    public async Task Rescan_BetterFileAdded_ChangesThePrimaryFile()
    {
        await AudioAsync("Song.mp3");
        await ScanAsync();

        await AudioAsync("Song.flac", AudioFormat.Flac);
        ScanResult result = await ScanAsync();

        result.Statistics.FilesAdded.Should().Be(1);
        result.Statistics.TracksAdded.Should().Be(0);
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await PrimaryAsync(db, "SONG")).Should().Equal("Song.flac");
    }

    [Test]
    public async Task Rescan_DeletedFilesAndFolders_RemoveTracksAlbumsAndArtists()
    {
        await AudioAsync("Keep/Album/01 - Stay.mp3");
        await AudioAsync("Keep/Album/02 - Go.mp3");
        await ImageAsync("Keep/Album/02 - Go.jpg", 50, 50);
        await AudioAsync("Gone/Record/01 - Old.mp3");
        await ScanAsync();

        File.Delete(_media.Combine("Keep/Album/02 - Go.mp3"));
        Directory.Delete(_media.Combine("Gone"), recursive: true);
        ScanResult result = await ScanAsync();

        result.Statistics.FilesRemoved.Should().Be(2);
        result.Statistics.TracksRemoved.Should().Be(2);
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.Tracks.Select(track => track.BaseName).ToListAsync()).Should().Equal("01 - Stay");
        (await db.Albums.Select(album => album.Title).ToListAsync()).Should().Equal("Album");
        (await db.Artists.Select(artist => artist.Name).ToListAsync()).Should().Equal("Keep");
        MediaFile picture = await db.MediaFiles.SingleAsync(file => file.FileName == "02 - Go.jpg");
        picture.TrackId.Should().BeNull();
        (await db.Covers.CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task Scan_EmptyMediaFolderWithALibrary_FailsAndRemovesNothing()
    {
        await AudioAsync("Band/Song.mp3");
        await ScanAsync();
        Directory.Delete(_media.Combine("Band"), recursive: true);

        Func<Task> act = () => ScanAsync();

        (await act.Should().ThrowAsync<JobFailedException>()).Which.Code.Should().Be(JobErrorCode.MediaFolderEmpty);
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.Tracks.CountAsync()).Should().Be(1);
    }

    [Test]
    public async Task Scan_MissingMediaFolder_Fails()
    {
        await using ServiceProvider services = CreateServices(_media.Combine("missing"));

        Func<Task> act = () => ScanAsync(services: services);

        (await act.Should().ThrowAsync<JobFailedException>()).Which.Code
            .Should().Be(JobErrorCode.MediaFolderNotFound);
    }

    [Test]
    public async Task Scan_SeveralSources_KeepsTheFilesOfEachSourceApart()
    {
        using TemporaryDirectory videos = new();
        await AudioAsync("Band/Song.mp3");
        await TestMediaGenerator.CreateAudioAsync(videos.Combine("Band/Song.mp3"), AudioFormat.Mp3);
        await TestMediaGenerator.CreateVideoAsync(videos.Combine("Band/Song.mkv"), VideoFormat.Mkv, 320, 240);
        MediaSource second = await AddSourceAsync("Videos", videos.Path);

        ScanResult result = await ScanAsync();

        result.Statistics.IsPartial.Should().BeFalse();
        result.Statistics.TracksAdded.Should().Be(2);
        result.Issues.Should().BeEmpty();
        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Track> tracks = await db.Tracks.Include(track => track.Files).ToListAsync();
        tracks.Should().HaveCount(2);
        Track first = tracks.Single(track => track.SourceId == MediaSource.DefaultId);
        first.HasVideo.Should().BeFalse();
        first.Files.Should().ContainSingle().Which.SourceId.Should().Be(MediaSource.DefaultId);
        Track other = tracks.Single(track => track.SourceId == second.Id);
        other.HasVideo.Should().BeTrue();
        other.Files.Should().HaveCount(2).And.OnlyContain(file => file.SourceId == second.Id);
        other.DirectoryPath.Should().Be("Band");
    }

    [Test]
    public async Task Scan_ScopeOfOneSource_LeavesTheOtherSourcesAlone()
    {
        using TemporaryDirectory videos = new();
        await AudioAsync("Band/Song.mp3");
        await TestMediaGenerator.CreateAudioAsync(videos.Combine("Clip.mp3"), AudioFormat.Mp3);
        MediaSource second = await AddSourceAsync("Videos", videos.Path);
        await ScanAsync();
        File.Delete(_media.Combine("Band/Song.mp3"));
        await TestMediaGenerator.CreateAudioAsync(videos.Combine("New.mp3"), AudioFormat.Mp3);

        ScanResult result = await ScanAsync(ScanScope.OfSources([second.Id]));

        result.Statistics.IsPartial.Should().BeTrue();
        result.Statistics.FilesAdded.Should().Be(1);
        result.Statistics.FilesRemoved.Should().Be(0);
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.Tracks.Select(track => track.BaseName).OrderBy(name => name).ToListAsync())
            .Should().Equal("Clip", "New", "Song");
    }

    [Test]
    public async Task Scan_SourceWithAMissingFolder_IsSkippedWithAnIssueAndTheOthersAreScanned()
    {
        await AudioAsync("Song.mp3");
        MediaSource missing = await AddSourceAsync(
            "Gone",
            _media.Combine("../missing-" + Guid.NewGuid().ToString("N")));

        ScanResult result = await ScanAsync();

        result.Statistics.TracksAdded.Should().Be(1);
        result.Issues.Should().ContainSingle().Which.Should().Be(
            new ScanIssue(string.Empty, ScanIssueCode.SourceNotFound, missing.Id, "Gone"));
    }

    [Test]
    public async Task Scan_EmptySourceWithALibrary_IsSkippedAndKeepsItsTracks()
    {
        using TemporaryDirectory videos = new();
        await AudioAsync("Song.mp3");
        await TestMediaGenerator.CreateAudioAsync(videos.Combine("Clip.mp3"), AudioFormat.Mp3);
        MediaSource second = await AddSourceAsync("Videos", videos.Path);
        await ScanAsync();
        File.Delete(videos.Combine("Clip.mp3"));

        ScanResult result = await ScanAsync();

        result.Issues.Should().ContainSingle().Which.Code.Should().Be(ScanIssueCode.SourceEmpty);
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.Tracks.CountAsync(track => track.SourceId == second.Id)).Should().Be(1);
    }

    [Test]
    public async Task Scan_DeactivatedSource_IsNotScannedAndKeepsItsTracks()
    {
        using TemporaryDirectory videos = new();
        await AudioAsync("Song.mp3");
        await TestMediaGenerator.CreateAudioAsync(videos.Combine("Clip.mp3"), AudioFormat.Mp3);
        MediaSource second = await AddSourceAsync("Videos", videos.Path);
        await ScanAsync();
        Directory.Delete(videos.Path, recursive: true);
        await SetActiveAsync(second.Id, false);

        ScanResult result = await ScanAsync();

        result.Issues.Should().BeEmpty();
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.Tracks.CountAsync(track => track.SourceId == second.Id)).Should().Be(1);
    }

    [Test]
    public async Task Scan_NoActiveSource_FailsWithNoMediaSources()
    {
        await SetActiveAsync(MediaSource.DefaultId, false);

        Func<Task> act = () => ScanAsync();

        (await act.Should().ThrowAsync<JobFailedException>()).Which.Code.Should().Be(JobErrorCode.NoMediaSources);
    }

    [Test]
    public async Task Scan_AllSourcesFail_FailsWithTheFirstProblem()
    {
        await AddSourceAsync("Gone", _media.Combine("../missing-" + Guid.NewGuid().ToString("N")));
        await using ServiceProvider services = CreateServices(_media.Combine("missing"));

        Func<Task> act = () => ScanAsync(services: services);

        (await act.Should().ThrowAsync<JobFailedException>()).Which.Code
            .Should().Be(JobErrorCode.MediaFolderNotFound);
    }

    [Test]
    public async Task RefreshFolder_OtherSource_ReadsTheFolderOfThatSource()
    {
        using TemporaryDirectory videos = new();
        await AudioAsync("Band/Song.mp3");
        MediaSource second = await AddSourceAsync("Videos", videos.Path);
        await ScanAsync();
        await TestMediaGenerator.CreateAudioAsync(videos.Combine("Band/Song.mp3"), AudioFormat.Mp3);

        await using (AsyncServiceScope serviceScope = _services.CreateAsyncScope())
        {
            ILibraryScanner scanner = serviceScope.ServiceProvider.GetRequiredService<ILibraryScanner>();
            (await scanner.RefreshFolderAsync(second.Id, "Band", ["Band/Song.mp3"])).Should().BeTrue();
        }

        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.MediaFiles.Select(file => file.SourceId).ToListAsync())
            .Should().BeEquivalentTo([MediaSource.DefaultId, second.Id]);
    }

    [Test]
    public async Task Scan_ReadOnlyAudioAndVideo_AreNotWritable()
    {
        await AudioAsync("Locked.mp3");
        await AudioAsync("Open.mp3");
        await VideoAsync("Open.mkv", 320, 240);
        File.SetAttributes(_media.Combine("Locked.mp3"), FileAttributes.ReadOnly);

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Dictionary<string, bool> writable = await db.MediaFiles.ToDictionaryAsync(
            file => file.FileName,
            file => file.IsWritable);
        writable.Should().BeEquivalentTo(new Dictionary<string, bool>
        {
            ["Locked.mp3"] = false,
            ["Open.mp3"] = true,
            ["Open.mkv"] = false,
        });
    }

    [Test]
    public async Task Scan_HiddenAndSystemFolders_AreIgnored()
    {
        await AudioAsync("Visible.mp3");
        await AudioAsync(".hidden/Secret.mp3");
        await AudioAsync("Album/@eaDir/Thumb.mp3");

        ScanResult result = await ScanAsync();

        result.Statistics.FilesFound.Should().Be(1);
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.MediaFiles.Select(file => file.RelativePath).ToListAsync()).Should().Equal("Visible.mp3");
    }

    [Test]
    public async Task PartialScan_OnlyTouchesItsFolders()
    {
        await AudioAsync("One/a.mp3");
        await AudioAsync("Two/b.mp3");
        await AudioAsync("Three/c.mp3");
        await ScanAsync();

        await AudioAsync("One/new.mp3");
        await AudioAsync("Two/ignored.mp3");
        Directory.Delete(_media.Combine("Three"), recursive: true);
        ScanResult result = await ScanAsync(ScanScope.Of(MediaSource.DefaultId, ["One", "Three"]));

        result.Statistics.IsPartial.Should().BeTrue();
        result.Statistics.FilesAdded.Should().Be(1);
        result.Statistics.FilesRemoved.Should().Be(1);
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.MediaFiles.Select(file => file.RelativePath).OrderBy(path => path).ToListAsync())
            .Should().Equal("One/a.mp3", "One/new.mp3", "Two/b.mp3");
    }

    [Test]
    public async Task Scan_DamagedFile_IsReportedAndTheScanSucceeds()
    {
        TestMediaGenerator.CreateCorruptFile(_media.Combine("Broken.mp3"));
        await AudioAsync("Fine.mp3");

        ScanResult result = await ScanAsync();

        result.Issues.Should().ContainSingle().Which.Path.Should().Be("Broken.mp3");
        result.Issues[0].Code.Should().BeOneOf(ScanIssueCode.ProbeFailed, ScanIssueCode.FileUnreadable);
        result.Statistics.FilesFailed.Should().Be(1);
        result.Statistics.TracksTotal.Should().Be(2);
    }

    [Test]
    public async Task Scan_FlacOfWhichNothingCanBeDecoded_IsReportedAsUnreadable()
    {
        // ffprobe reads the header of this file and reports a FLAC stream; only decoding shows it holds no audio.
        TestMediaGenerator.CreateFlacWithoutAudio(_media.Combine("Broken.flac"));
        await AudioAsync("Fine.flac", AudioFormat.Flac);

        ScanResult result = await ScanAsync();

        result.Issues.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Path = "Broken.flac",
            Code = ScanIssueCode.FileUnreadable,
        });
        result.Statistics.FilesFailed.Should().Be(1);
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.MediaFiles.SingleAsync(file => file.FileName == "Broken.flac")).Issue
            .Should().Be(MediaFileIssue.Unreadable);
        (await db.MediaFiles.SingleAsync(file => file.FileName == "Fine.flac")).Issue.Should().BeNull();
    }

    [Test]
    public async Task Scan_ProtectedFileAlone_FormsNoSongAndIsReported()
    {
        await TestMediaGenerator.CreateProtectedAudioAsync(
            _media.Combine("Band/Bought.m4p"),
            new TestTags { Title = "Bought", Artist = "Band" });
        await AudioAsync("Band/Fine.mp3");

        ScanResult result = await ScanAsync();

        result.Issues.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Path = "Band/Bought.m4p",
            Code = ScanIssueCode.FileProtected,
        });
        result.Statistics.TracksTotal.Should().Be(1);
        await using WaveMpDbContext db = _database.CreateDbContext();
        MediaFile file = await db.MediaFiles.SingleAsync(file => file.FileName == "Bought.m4p");
        (file.Kind, file.Issue, file.TrackId, file.IsPrimary)
            .Should().Be((MediaFileKind.Audio, MediaFileIssue.Protected, (Guid?)null, false));
        file.Tags.Title.Should().Be("Bought");
        (await db.Tracks.AnyAsync(track => track.NormalizedBaseName == "BOUGHT")).Should().BeFalse();
    }

    [Test]
    public async Task Scan_ProtectedFileNextToAPlayableOne_BelongsToTheSongWithoutPlaying()
    {
        await TestMediaGenerator.CreateProtectedAudioAsync(_media.Combine("Song.m4p"));
        await AudioAsync("Song.mp3", AudioFormat.Mp3, bitrate: 64);

        await ScanAsync();

        await using WaveMpDbContext db = _database.CreateDbContext();
        Track song = await LoadTrackAsync(db, "SONG");
        song.HasAudio.Should().BeTrue();
        song.Files.Should().HaveCount(2);
        song.Files.Where(file => file.IsPrimary).Select(file => file.FileName).Should().Equal("Song.mp3");
        song.Files.Single(file => file.FileName == "Song.m4p").Issue.Should().Be(MediaFileIssue.Protected);
    }

    [Test]
    public async Task Scan_KnownSongReadByAnOlderVersion_IsCheckedAgainAndLeavesTheLibraryWhenProtected()
    {
        string path = _media.Combine("Bought.m4p");
        await TestMediaGenerator.CreateAudioAsync(path, AudioFormat.M4a);
        await ScanAsync();

        // The file gets the marker of a protection with the same size and time: a scan does not read it again.
        DateTime modified = File.GetLastWriteTimeUtc(path);
        byte[] bytes = await File.ReadAllBytesAsync(path);
        "drms"u8.CopyTo(bytes.AsSpan(bytes.AsSpan().IndexOf("mp4a"u8)));
        await File.WriteAllBytesAsync(path, bytes);
        File.SetLastWriteTimeUtc(path, modified);
        ScanResult unchanged = await ScanAsync();
        unchanged.Issues.Should().BeEmpty();
        unchanged.Statistics.TracksTotal.Should().Be(1);

        // Read by an older version of the scan, as after an update: the next scan reads it again.
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            await db.MediaFiles.ExecuteUpdateAsync(setters => setters
                .SetProperty(file => file.MetadataVersion, ScannerVersions.AudioMetadata - 1));
        }

        ScanResult result = await ScanAsync();

        result.Issues.Should().ContainSingle().Which.Code.Should().Be(ScanIssueCode.FileProtected);
        result.Statistics.TracksRemoved.Should().Be(1);
        await using WaveMpDbContext check = _database.CreateDbContext();
        MediaFile file = await check.MediaFiles.SingleAsync();
        (file.Issue, file.MetadataVersion, file.TrackId)
            .Should().Be((MediaFileIssue.Protected, ScannerVersions.AudioMetadata, (Guid?)null));
        (await check.Tracks.CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task RefreshFolderAsync_ChangedFile_UpdatesTheTrack()
    {
        await AudioAsync("Band/Album/01 - One.mp3", tags: new TestTags { Title = "Before", Genre = "Rock" });
        await ScanAsync();

        await ChangeAudioAsync("Band/Album/01 - One.mp3", new TestTags { Title = "After", Genre = "Jazz" });
        bool changed = await RefreshAsync("Band/Album");

        changed.Should().BeTrue();
        await using WaveMpDbContext db = _database.CreateDbContext();
        Track track = await LoadTrackAsync(db, "01 - ONE");
        (track.Title, track.Genre?.Name).Should().Be(("After", "Jazz"));
        track.Files.Single().Tags.Title.Should().Be("After");
    }

    [Test]
    public async Task RefreshFolderAsync_FileWithTheSameSizeAndTime_IsReadAgainOnlyIfNamed()
    {
        string path = "Band/Album/01 - One.mp3";
        await AudioAsync(path, tags: new TestTags { Title = "Before" });
        DateTime modified = File.GetLastWriteTimeUtc(_media.Combine(path));
        await ScanAsync();

        // Tags written in place may keep the size (padding) and, on coarse file systems, the change time.
        await AudioAsync(path, tags: new TestTags { Title = "Behind" });
        File.SetLastWriteTimeUtc(_media.Combine(path), modified);
        bool unnamed = await RefreshAsync("Band/Album");
        bool named = await RefreshAsync("Band/Album", path);

        (unnamed, named).Should().Be((false, true));
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await LoadTrackAsync(db, "01 - ONE")).Title.Should().Be("Behind");
    }

    [Test]
    public async Task RefreshFolderAsync_LeavesOtherFoldersAndSubfoldersAlone()
    {
        await AudioAsync("Band/Album/01 - One.mp3", tags: new TestTags { Title = "One" });
        await AudioAsync("Band/Album/CD2/01 - Two.mp3", tags: new TestTags { Title = "Two" });
        await AudioAsync("Other/01 - Three.mp3", tags: new TestTags { Title = "Three" });
        await ScanAsync();

        await ChangeAudioAsync("Band/Album/01 - One.mp3", new TestTags { Title = "One changed" });
        await ChangeAudioAsync("Band/Album/CD2/01 - Two.mp3", new TestTags { Title = "Two changed" });
        await ChangeAudioAsync("Other/01 - Three.mp3", new TestTags { Title = "Three changed" });
        await AudioAsync("Other/02 - New.mp3");
        await RefreshAsync("Band/Album");

        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.Tracks.OrderBy(track => track.Title).Select(track => track.Title).ToListAsync())
            .Should().Equal("One changed", "Three", "Two");
    }

    [Test]
    public async Task RefreshFolderAsync_MediaFolder_ReadsTheFilesOfTheRoot()
    {
        await AudioAsync("Loose.mp3", tags: new TestTags { Title = "Loose" });
        await ScanAsync();

        await ChangeAudioAsync("Loose.mp3", new TestTags { Title = "Loose changed" });
        bool changed = await RefreshAsync(string.Empty);

        changed.Should().BeTrue();
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await LoadTrackAsync(db, "LOOSE")).Title.Should().Be("Loose changed");
    }

    [Test]
    public async Task RefreshFolderAsync_NewAlbum_RemovesTheOldAlbumAndSetsTheAlbumCover()
    {
        await AudioAsync("Band/Record/01 - One.mp3", tags: new TestTags { Artist = "Band", Album = "Old Name" });
        await ImageAsync("Band/Record/cover.jpg", 100, 100);
        await ScanAsync();

        await ChangeAudioAsync(
            "Band/Record/01 - One.mp3",
            new TestTags { Artist = "Other Band", Album = "New Name" });
        await RefreshAsync("Band/Record");

        await using WaveMpDbContext db = _database.CreateDbContext();
        Album album = await db.Albums
            .Include(item => item.AlbumArtist)
            .Include(item => item.Covers).ThenInclude(cover => cover.MediaFile)
            .SingleAsync();
        album.Title.Should().Be("New Name");
        album.AlbumArtist!.Name.Should().Be("Other Band");
        album.Covers.Should().ContainSingle().Which.MediaFile!.FileName.Should().Be("cover.jpg");
        (await db.Artists.Select(artist => artist.Name).ToListAsync()).Should().Equal("Other Band");
    }

    [Test]
    public async Task RefreshFolder_AlbumRenamedSongBySong_CarriesTheDataOverOnceTheOldAlbumIsEmpty()
    {
        TestTags tags = new() { Artist = "Band", Album = "Old Name" };
        await AudioAsync("Band/Record/01.mp3", tags: tags with { Title = "One" });
        await AudioAsync("Band/Record/02.mp3", tags: tags with { Title = "Two" });
        await ScanAsync();
        Guid oldId;
        await using (WaveMpDbContext before = _database.CreateDbContext())
        {
            oldId = (await LoadAlbumAsync(before, "Old Name")).Id;
        }

        AlbumData data = await GiveAlbumDataAsync(oldId, oldId, oldId);

        // As the metadata editor does: it writes one song and reads its folder again.
        await ChangeAudioAsync("Band/Record/01.mp3", tags with { Title = "One", Album = "New Name" });
        (await RefreshAsync("Band/Record", "Band/Record/01.mp3")).Should().BeTrue();

        Guid newId;
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            // The old album still has a song: it keeps its data, and the move waits for its last song.
            Album renamed = await LoadAlbumAsync(db, "New Name");
            newId = renamed.Id;
            renamed.Tracks.Count.Should().Be(1);
            Album old = await LoadAlbumAsync(db, "Old Name");
            (old.Id, old.Tracks.Count).Should().Be((oldId, 1));
            (await FavoritesAsync(db, data)).Select(favorite => favorite.AlbumId).Should().Equal(oldId, oldId);
            (await db.OnlineCovers.Select(cover => cover.AlbumId).ToListAsync()).Should().Equal(oldId);
            (await db.AlbumMoves.Select(move => new { move.FromAlbumId, move.ToAlbumId, move.TrackCount })
                    .ToListAsync())
                .Should().BeEquivalentTo([new { FromAlbumId = oldId, ToAlbumId = newId, TrackCount = 1 }]);
        }

        await ChangeAudioAsync("Band/Record/02.mp3", tags with { Title = "Two", Album = "New Name" });
        (await RefreshAsync("Band/Record", "Band/Record/02.mp3")).Should().BeTrue();

        await using (WaveMpDbContext after = _database.CreateDbContext())
        {
            Album album = await after.Albums.Include(item => item.Tracks).SingleAsync();
            (album.Id, album.Title, album.Tracks.Count).Should().Be((newId, "New Name", 2));
        }

        await ExpectAlbumDataAsync(newId, data);
    }

    [Test]
    public async Task RefreshFolder_ArtistNameOfAllSongsChanged_CarriesTheArtistDataOverToTheNewArtist()
    {
        TestTags tags = new() { Artist = "Band", Album = "Record" };
        await AudioAsync("Band/Record/01.mp3", tags: tags with { Title = "One" });
        await AudioAsync("Band/Record/02.mp3", tags: tags with { Title = "Two" });
        await ScanAsync();
        ArtistData data = await GiveArtistDataAsync("Band");

        // As the metadata editor does for the songs of a folder: it writes them and reads their folder again.
        await ChangeAudioAsync("Band/Record/01.mp3", tags with { Title = "One", Artist = "The Band" });
        await ChangeAudioAsync("Band/Record/02.mp3", tags with { Title = "Two", Artist = "The Band" });
        (await RefreshAsync("Band/Record", "Band/Record/01.mp3", "Band/Record/02.mp3")).Should().BeTrue();

        await ExpectArtistDataAsync("The Band", data);
    }

    [Test]
    public async Task RefreshFolder_ArtistRenamedSongBySong_CarriesTheDataOverOnceTheOldArtistIsEmpty()
    {
        TestTags tags = new() { Artist = "Band", Album = "Record" };
        await AudioAsync("Band/Record/01.mp3", tags: tags with { Title = "One" });
        await AudioAsync("Band/Record/02.mp3", tags: tags with { Title = "Two" });
        await ScanAsync();
        ArtistData data = await GiveArtistDataAsync("Band");

        // As the metadata editor does: it writes one song and reads its folder again.
        await ChangeAudioAsync("Band/Record/01.mp3", tags with { Title = "One", Artist = "The Band" });
        (await RefreshAsync("Band/Record", "Band/Record/01.mp3")).Should().BeTrue();

        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            // The old artist still has a song: it keeps its data, and the move waits for its last song.
            Guid newId = await ArtistIdAsync(db, "The Band");
            (await ArtistFavoritesAsync(db, data.First, data.Second)).Select(favorite => favorite.ArtistId)
                .Should().Equal(data.OldArtistId, data.OldArtistId);
            (await SourceOfPlaybackAsync(db, data.Second)).Should().Be(data.OldArtistId);
            (await ArtistMovesAsync(db)).Should().Equal((data.OldArtistId, newId, 1));
        }

        await ChangeAudioAsync("Band/Record/02.mp3", tags with { Title = "Two", Artist = "The Band" });
        (await RefreshAsync("Band/Record", "Band/Record/02.mp3")).Should().BeTrue();

        await ExpectArtistDataAsync("The Band", data);
    }

    [Test]
    public async Task RefreshFolderAsync_MissingFolder_ChangesNothing()
    {
        await AudioAsync("Band/Album/01 - One.mp3");
        await ScanAsync();
        Directory.Delete(_media.Combine("Band/Album"), recursive: true);

        bool changed = await RefreshAsync("Band/Album");

        changed.Should().BeFalse();
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.Tracks.CountAsync()).Should().Be(1);
    }

    [Test]
    public async Task RefreshFolderAsync_UnchangedFolder_ReturnsFalse()
    {
        await AudioAsync("Band/Album/01 - One.mp3");
        await ScanAsync();

        (await RefreshAsync("Band/Album")).Should().BeFalse();
    }

    [Test]
    public async Task RefreshFolderAsync_WhileTheLockIsHeld_Waits()
    {
        await AudioAsync("Band/Album/01 - One.mp3", tags: new TestTags { Title = "Before" });
        await ScanAsync();
        await ChangeAudioAsync("Band/Album/01 - One.mp3", new TestTags { Title = "After" });
        LibraryWriteLock writeLock = _services.GetRequiredService<LibraryWriteLock>();

        Task<bool> refresh;
        using (await writeLock.AcquireAsync())
        {
            refresh = RefreshAsync("Band/Album");
            await Task.Delay(200);
            refresh.IsCompleted.Should().BeFalse();
        }

        (await refresh.WaitAsync(TimeSpan.FromSeconds(30))).Should().BeTrue();
    }

    [Test]
    public async Task ScanAsync_WhileTheMaintenanceLockIsHeld_WaitsAndThenScans()
    {
        await AudioAsync("Band/Album/01 - One.mp3");
        LibraryMaintenanceLock maintenanceLock = _services.GetRequiredService<LibraryMaintenanceLock>();

        Task<ScanResult> scan;
        using (await maintenanceLock.AcquireAsync())
        {
            scan = ScanAsync();
            await Task.Delay(300);
            scan.IsCompleted.Should().BeFalse("an organize run holds the lock");
            await using WaveMpDbContext db = _database.CreateDbContext();
            (await db.Tracks.CountAsync()).Should().Be(0);
        }

        (await scan.WaitAsync(TimeSpan.FromSeconds(60))).Statistics.TracksTotal.Should().Be(1);
        maintenanceLock.IsHeld.Should().BeFalse();
    }

    [Test]
    public async Task RefreshFolderAsync_DuringAScan_DoesNotChangeItsProgress()
    {
        await AudioAsync("Band/Album/01 - One.mp3", tags: new TestTags { Title = "Before" });
        await ScanAsync();
        await ChangeAudioAsync("Band/Album/01 - One.mp3", new TestTags { Title = "After" });
        IScanProgressTracker progress = _services.GetRequiredService<IScanProgressTracker>();
        var runId = Guid.NewGuid();
        progress.Start(runId);
        progress.Planned(3, 7);
        ScanProgress before = progress.Get(runId)!;

        (await RefreshAsync("Band/Album")).Should().BeTrue();

        progress.Get(runId).Should().Be(before);
        progress.Complete(runId);
    }

    private static (string Title, string? Artist, string? Album, int? Track, int? Disc) Describe(
        IEnumerable<Track> tracks,
        string directory,
        string baseName)
    {
        Track track = tracks.Single(item => item.DirectoryPath == directory && item.BaseName == baseName);
        return (track.Title, track.Artist?.Name, track.Album?.Title, track.TrackNumber, track.DiscNumber);
    }

    /// <summary>
    /// A library as grouping version 2 left it: a flagged compilation as an album per artist (one of them the artist
    /// of the folder, as album artist), each marked and with the cover of the folder, and an album without flag.
    /// Returns the ids of the tracks by their path and the id of the album without flag.
    /// </summary>
    private async Task<(Dictionary<string, Guid> TrackIds, Guid UnaffectedAlbumId)>
        CreateLibraryOfGroupingVersion2Async()
    {
        TestTags hits = new() { Album = "Hits", Compilation = "1" };
        await AudioAsync("Sampler/Hits/01 - A - One.mp3", tags: hits with { Title = "One" });
        await AudioAsync("Sampler/Hits/02 - B - Two.mp3", tags: hits with { Title = "Two", Artist = "Guest" });
        await AudioAsync("Sampler/Hits/03 - C - Three.mp3", tags: hits with { Title = "Three", Artist = "Other" });
        await ImageAsync("Sampler/Hits/cover.jpg", 100, 100);
        await AudioAsync(
            "Band/Record/01.mp3",
            tags: new TestTags { Title = "Four", Artist = "Band", Album = "Record" });
        await ScanAsync();

        // Without the stored flag, the current rules form exactly the albums of version 2.
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            await db.MediaFiles.ExecuteUpdateAsync(setters =>
                setters.SetProperty(file => file.Tags.IsCompilation, false));
            await db.MediaSources.ExecuteUpdateAsync(setters =>
                setters.SetProperty(source => source.AlbumGroupingVersion, 0));
        }

        await ScanAsync();

        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            List<string> albumArtists = await db.Albums
                .Where(album => album.Title == "Hits")
                .Select(album => album.AlbumArtist!.Name)
                .ToListAsync();
            albumArtists.Should().BeEquivalentTo("Sampler", "Guest", "Other");
            await db.MediaFiles
                .Where(file => file.Kind == MediaFileKind.Audio && file.DirectoryPath == "Sampler/Hits")
                .ExecuteUpdateAsync(setters => setters.SetProperty(file => file.Tags.IsCompilation, true));
            await db.Albums
                .Where(album => album.Title == "Hits")
                .ExecuteUpdateAsync(setters => setters.SetProperty(album => album.IsCompilation, true));
            await db.MediaSources.ExecuteUpdateAsync(setters =>
                setters.SetProperty(source => source.AlbumGroupingVersion, 2));

            return (
                await db.Tracks.ToDictionaryAsync(
                    track => track.DirectoryPath + "/" + track.BaseName,
                    track => track.Id),
                (await db.Albums.SingleAsync(album => album.Title == "Record")).Id);
        }
    }

    /// <summary>
    /// Expects the library of <see cref="CreateLibraryOfGroupingVersion2Async"/> formed again by the rules of now:
    /// one compilation with mark and cover, nothing without tracks, and the ids that must stay. Returns the id of the
    /// compilation.
    /// </summary>
    private async Task<Guid> ExpectRegroupedCompilationAsync(
        Dictionary<string, Guid> trackIds,
        Guid unaffectedAlbumId)
    {
        await using WaveMpDbContext db = _database.CreateDbContext();
        (await db.Tracks.ToDictionaryAsync(track => track.DirectoryPath + "/" + track.BaseName, track => track.Id))
            .Should().BeEquivalentTo(trackIds);
        Album compilation = await LoadAlbumAsync(db, "Hits");
        (compilation.AlbumArtistId, compilation.Tracks.Count, compilation.IsCompilation)
            .Should().Be(((Guid?)null, 3, true));
        compilation.Covers.Should().ContainSingle()
            .Which.MediaFile!.RelativePath.Should().Be("Sampler/Hits/cover.jpg");
        Album record = await LoadAlbumAsync(db, "Record");
        (record.Id, record.IsCompilation).Should().Be((unaffectedAlbumId, false));
        (await db.Albums.CountAsync()).Should().Be(2);

        // The artist of the folder was only the album artist of an old album.
        (await db.Artists.Select(artist => artist.Name).ToListAsync())
            .Should().BeEquivalentTo("A", "Guest", "Other", "Band");
        (await db.MediaSources.Select(source => source.AlbumGroupingVersion).ToListAsync())
            .Should().Equal(ScannerVersions.AlbumGrouping);
        return compilation.Id;
    }

    /// <summary>
    /// A library as version 1.0.106 left it: a flagged compilation as an album per artist (one of them the artist of
    /// the folder, as album artist), with audio files read by metadata version 1 (no stored flag), no album marked as
    /// compilation and albums formed by grouping version 2. Returns the ids of the albums "Hits" by their album artist.
    /// </summary>
    private async Task<Dictionary<string, Guid>> CreateLibraryOfVersion106Async()
    {
        await CreateLibraryOfGroupingVersion2Async();
        return await ReadByVersion106Async();
    }

    /// <summary>
    /// Turns the library into one read by version 1.0.106, which did not store the compilation flag: audio files of
    /// metadata version 1 without flag, no album marked as compilation and grouping version 2. Returns the ids of the
    /// albums "Hits" by the name of their album artist.
    /// </summary>
    private async Task<Dictionary<string, Guid>> ReadByVersion106Async()
    {
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            await db.MediaFiles
                .Where(file => file.Kind == MediaFileKind.Audio)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(file => file.MetadataVersion, 1)
                    .SetProperty(file => file.Tags.IsCompilation, false));
            await db.Albums.ExecuteUpdateAsync(setters => setters.SetProperty(album => album.IsCompilation, false));
            await db.MediaSources.ExecuteUpdateAsync(setters =>
                setters.SetProperty(source => source.AlbumGroupingVersion, 2));
        }

        return await OldHitsAlbumsAsync();
    }

    /// <summary>
    /// The ids of the albums "Hits" by the name of their album artist.
    /// </summary>
    private async Task<Dictionary<string, Guid>> OldHitsAlbumsAsync()
    {
        await using WaveMpDbContext db = _database.CreateDbContext();
        return await db.Albums
            .Where(album => album.Title == "Hits")
            .Select(album => new { album.AlbumArtist!.Name, album.Id })
            .ToDictionaryAsync(album => album.Name, album => album.Id);
    }

    /// <summary>
    /// Gives albums the data that must follow their songs: the first profile marks two of them (the earlier time
    /// counts), the second profile marks the third one and plays it, the admin chose an online cover for the third
    /// one, and each was added at another time. The same album may be passed for all three.
    /// <see cref="ExpectAlbumDataAsync"/> expects the result on the album that got their songs.
    /// </summary>
    private async Task<AlbumData> GiveAlbumDataAsync(Guid favoredTwice, Guid earliest, Guid covered)
    {
        LibrarySeed seed = new();
        User first = seed.User();
        User second = seed.User();
        var onlineCoverId = Guid.CreateVersion7();
        await using WaveMpDbContext db = _database.CreateDbContext();
        await seed.SaveAsync(db);
        _users.AddRange([first.Id, second.Id]);
        if (favoredTwice != earliest)
        {
            db.Favorites.Add(AlbumFavorite(first, favoredTwice, _day.AddDays(3)));
        }

        db.Favorites.AddRange(
            AlbumFavorite(first, earliest, _day.AddDays(1)),
            AlbumFavorite(second, covered, _day.AddDays(2)));
        db.OnlineCovers.Add(OnlineCoverOf(onlineCoverId, covered));
        db.PlaybackStates.Add(new PlaybackState
        {
            UserId = second.Id,
            TrackIds = [Guid.NewGuid()],
            CurrentIndex = 0,
            PositionMilliseconds = 0,
            Shuffle = false,
            Repeat = RepeatMode.Off,
            SourceKind = PlaybackSourceKind.Album,
            SourceId = covered,
            RadioKind = PlaybackRadioKind.Album,
            RadioSeedId = covered,
            DeviceId = "device",
            DeviceName = "Device",
            ChangedAt = _day,
        });
        await db.SaveChangesAsync();
        await SetAlbumAsync(db, favoredTwice, _day.AddDays(-2));
        await SetAlbumAsync(db, covered, _day.AddDays(-1));
        await SetAlbumAsync(db, earliest, _day.AddDays(-5));
        return new AlbumData(first, second, onlineCoverId);
    }

    /// <summary>
    /// Expects the data of <see cref="GiveAlbumDataAsync"/> on the album: the favorites of both profiles with the
    /// earliest time, the online cover, the source of the player and the earliest date added, and no
    /// move left behind.
    /// </summary>
    private async Task ExpectAlbumDataAsync(Guid albumId, AlbumData data)
    {
        await using WaveMpDbContext db = _database.CreateDbContext();
        Album album = await db.Albums.SingleAsync(item => item.Id == albumId);

        // Every loss is reported, not only the first one.
        using AssertionScope scope = new();
        (await FavoritesAsync(db, data)).Should().BeEquivalentTo([
            (data.First.Id, albumId, _day.AddDays(1)),
            (data.Second.Id, albumId, _day.AddDays(2)),
        ]);
        (await db.OnlineCovers.Select(cover => new { cover.Id, cover.AlbumId }).ToListAsync())
            .Should().BeEquivalentTo([new { Id = data.OnlineCoverId, AlbumId = (Guid?)albumId }]);
        (await db.PlaybackStates
                .Where(state => state.UserId == data.Second.Id)
                .Select(state => new { state.SourceId, state.RadioSeedId })
                .SingleAsync())
            .Should().Be(new { SourceId = (Guid?)albumId, RadioSeedId = (Guid?)albumId });
        album.FirstSeenAt.Should().Be(_day.AddDays(-5));
        (await db.AlbumMoves.CountAsync()).Should().Be(0);
    }

    /// <summary>
    /// Gives the artist two profiles that marked it as favorite (one day and two days after the test day), a list in
    /// the player of the second profile started from it, and a first seen date five days before the test day.
    /// </summary>
    private async Task<ArtistData> GiveArtistDataAsync(string name)
    {
        LibrarySeed seed = new();
        User first = seed.User();
        User second = seed.User();
        await using WaveMpDbContext db = _database.CreateDbContext();
        await seed.SaveAsync(db);
        _users.AddRange([first.Id, second.Id]);
        Guid artistId = await ArtistIdAsync(db, name);
        db.Favorites.AddRange(
            ArtistFavorite(first, artistId, _day.AddDays(1)),
            ArtistFavorite(second, artistId, _day.AddDays(2)));
        db.PlaybackStates.Add(PlaybackStateOf(second, PlaybackSourceKind.Artist, artistId));
        var uploadedPictureId = Guid.CreateVersion7();
        var onlinePictureId = Guid.CreateVersion7();
        var musicBrainzArtistId = Guid.NewGuid();
        db.ArtistPictures.AddRange(
            ArtistPictureOf(uploadedPictureId, artistId, ArtistPictureKind.Uploaded),
            ArtistPictureOf(onlinePictureId, artistId, ArtistPictureKind.Online));
        await db.SaveChangesAsync();
        await SetArtistFirstSeenAsync(db, artistId, _day.AddDays(-5));
        await db.Artists
            .Where(artist => artist.Id == artistId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(artist => artist.MusicBrainzArtistId, musicBrainzArtistId));
        return new ArtistData(first, second, artistId, uploadedPictureId, onlinePictureId, musicBrainzArtistId);
    }

    /// <summary>
    /// Expects the data of <see cref="GiveArtistDataAsync"/> on the artist of the name: the favorites of both profiles
    /// with their times, the source of the player, the earliest date added, the uploaded and the online picture and the
    /// MusicBrainz artist, and the old artist gone with its moves.
    /// </summary>
    private async Task ExpectArtistDataAsync(string name, ArtistData data)
    {
        await using WaveMpDbContext db = _database.CreateDbContext();
        Artist artist = await db.Artists.SingleAsync(item => item.Name == name);

        // Every loss is reported, not only the first one.
        using AssertionScope scope = new();
        artist.Id.Should().NotBe(data.OldArtistId);
        (await db.Artists.AnyAsync(item => item.Id == data.OldArtistId)).Should().BeFalse();
        (await ArtistFavoritesAsync(db, data.First, data.Second)).Should().BeEquivalentTo([
            (data.First.Id, artist.Id, _day.AddDays(1)),
            (data.Second.Id, artist.Id, _day.AddDays(2)),
        ]);
        (await SourceOfPlaybackAsync(db, data.Second)).Should().Be(artist.Id);
        artist.FirstSeenAt.Should().Be(_day.AddDays(-5));
        artist.MusicBrainzArtistId.Should().Be(data.MusicBrainzArtistId);
        (await db.ArtistPictures
                .Where(picture => picture.ArtistId == artist.Id)
                .Select(picture => picture.Id)
                .ToListAsync())
            .Should().BeEquivalentTo([data.UploadedPictureId, data.OnlinePictureId]);
        (await db.ArtistMoves.CountAsync()).Should().Be(0);
    }

    /// <summary>
    /// A folder with the song <c>Song</c> (an MP3 file, a better FLAC file and a picture) and the song <c>Other</c>,
    /// and the songs <c>First</c> and <c>Last</c> in the folder <c>Mix</c>, which stays.
    /// </summary>
    private async Task CreateSongsWithDataAsync(string folder)
    {
        TestTags record = new() { Artist = "Band", Album = "Record" };
        await AudioAsync($"{folder}/Song.mp3", tags: record with { Title = "Song", Track = "1" });
        await AudioAsync($"{folder}/Song.flac", AudioFormat.Flac, record with { Title = "Song", Track = "1" });
        await ImageAsync($"{folder}/Song.jpg", 120, 120);
        await AudioAsync($"{folder}/Other.mp3", tags: record with { Title = "Other", Track = "2" });
        await AudioAsync("Mix/First.mp3", tags: new TestTags { Title = "First", Artist = "Mixer" });
        await AudioAsync("Mix/Last.mp3", tags: new TestTags { Title = "Last", Artist = "Mixer" });
    }

    /// <summary>
    /// Gives the song <c>Song</c> of <see cref="CreateSongsWithDataAsync"/> everything that belongs to a song:
    /// favorites and ratings of two profiles, plays, a place in the middle of a playlist and of a saved queue, a file
    /// selection of the MP3 file (not the better FLAC file), the review state, an earlier date added, a video
    /// offset, an online cover and downloaded lyrics.
    /// </summary>
    private async Task<SongData> GiveSongDataAsync(string folder)
    {
        Dictionary<string, Track> tracks;
        Dictionary<string, Guid> files;
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            tracks = await db.Tracks.AsNoTracking().ToDictionaryAsync(track => track.Title);
            files = await db.MediaFiles.AsNoTracking().ToDictionaryAsync(file => file.RelativePath, file => file.Id);
        }

        Track song = tracks["Song"];
        await using (AsyncServiceScope serviceScope = _services.CreateAsyncScope())
        {
            FileSelectionResult selected = await serviceScope.ServiceProvider
                .GetRequiredService<IFileSelectionService>()
                .SetAsync(song.Id, new FileChoices(files[$"{folder}/Song.mp3"]));
            selected.Status.Should().Be(FileSelectionStatus.Done);
        }

        LibrarySeed seed = new();
        User first = seed.User();
        User second = seed.User();
        seed.Favorite(first, song, _day.AddDays(1));
        seed.Favorite(second, song, _day.AddDays(2));
        seed.Rating(first, song, 5);
        seed.Rating(second, song, 3);
        seed.Play(first, song, _day.AddDays(3));
        seed.Play(first, song, _day.AddDays(4));
        seed.Play(second, song, _day.AddDays(5));
        Playlist playlist = seed.Playlist(first, "Road", tracks["First"], song, tracks["Last"]);
        var onlineCoverId = Guid.CreateVersion7();
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            await seed.SaveAsync(db);
            _users.AddRange([first.Id, second.Id]);
            db.OnlineCovers.Add(new OnlineCover
            {
                Id = onlineCoverId,
                TrackId = song.Id,
                FileName = onlineCoverId + ".jpg",
                MimeType = "image/jpeg",
                Size = 1000,
                ReleaseId = Guid.NewGuid(),
                CreatedAt = _day,
            });
            db.LyricsDownloads.Add(new LyricsDownload
            {
                TrackId = song.Id,
                Status = LyricsDownloadStatus.SavedToDatabase,
                Content = "La la la",
                CheckedAt = _day,
            });
            db.PlaybackStates.Add(new PlaybackState
            {
                UserId = second.Id,
                TrackIds = [tracks["First"].Id, song.Id, tracks["Last"].Id],
                CurrentIndex = 1,
                PositionMilliseconds = 0,
                Shuffle = false,
                Repeat = RepeatMode.Off,
                SourceKind = PlaybackSourceKind.Playlist,
                SourceId = playlist.Id,
                DeviceId = "device",
                DeviceName = "Device",
                ChangedAt = _day,
            });
            await db.SaveChangesAsync();
            await db.Tracks.Where(track => track.Id == song.Id).ExecuteUpdateAsync(setters => setters
                .SetProperty(track => track.FirstSeenAt, _day.AddDays(-10))
                .SetProperty(track => track.ReviewedAt, _day)
                .SetProperty(track => track.ReviewedByUserId, first.Id)
                .SetProperty(track => track.VideoSongStartMilliseconds, 250)
                .SetProperty(track => track.AudioSongEndMilliseconds, 90_000));
        }

        return new SongData(
            first,
            second,
            song.Id,
            tracks.ToDictionary(track => track.Key, track => track.Value.Id),
            files[$"{folder}/Song.mp3"],
            onlineCoverId,
            playlist.Id);
    }

    /// <summary>
    /// Expects all data of <see cref="GiveSongDataAsync"/> on the song, which lies in <paramref name="folder"/> with
    /// the base name <paramref name="baseName"/> now, every song with its id, no file left at its old place, and a scan
    /// that neither added nor removed a song. The song <c>Other</c> lies in <paramref name="otherFolder"/>, if given.
    /// </summary>
    private async Task ExpectSongDataAsync(
        ScanResult result,
        SongData data,
        string folder,
        string baseName,
        string? otherFolder = null)
    {
        await using WaveMpDbContext db = _database.CreateDbContext();

        // Every loss is reported, not only the first one.
        using AssertionScope scope = new();
        (result.Statistics.TracksAdded, result.Statistics.TracksRemoved).Should().Be((0, 0));
        (await db.Tracks.ToDictionaryAsync(track => track.Title, track => track.Id))
            .Should().BeEquivalentTo(data.TrackIds);
        Track? song = await db.Tracks
            .Include(track => track.Files)
            .Include(track => track.Covers)
            .Include(track => track.FileSelections)
            .SingleOrDefaultAsync(track => track.Id == data.SongId);
        song.Should().NotBeNull();
        if (song is not null)
        {
            (song.DirectoryPath, song.BaseName).Should().Be((folder, baseName));
            song.FirstSeenAt.Should().Be(_day.AddDays(-10));
            (song.ReviewedAt, song.ReviewedByUserId).Should().Be(((DateTimeOffset?)_day, (Guid?)data.First.Id));
            (song.VideoSongStartMilliseconds, song.AudioSongEndMilliseconds).Should().Be(((int?)250, (int?)90_000));
            song.Files.Select(file => (file.RelativePath, file.IsPrimary)).Should().BeEquivalentTo([
                ($"{folder}/{baseName}.mp3", true),
                ($"{folder}/{baseName}.flac", false),
                ($"{folder}/{baseName}.jpg", false),
            ]);
            MediaFile? mp3 = song.Files.SingleOrDefault(file => file.Extension == "mp3");
            MediaFile? picture = song.Files.SingleOrDefault(file => file.Extension == "jpg");
            mp3?.Id.Should().Be(data.Mp3FileId);
            song.FileSelections
                .Select(
                    selection => (
                        selection.Category,
                        selection.MediaFileId,
                        selection.RelativePath,
                        selection.IsMissing))
                .Should().BeEquivalentTo([
                    (FileSelectionCategory.Audio, mp3?.Id ?? Guid.Empty, mp3?.RelativePath, false),
                ]);
            song.Covers.Where(cover => cover.IsPrimary).Select(cover => cover.MediaFileId)
                .Should().Equal(picture?.Id ?? Guid.Empty);
        }

        (await db.MediaFiles.Select(file => file.RelativePath).ToListAsync()).Should().BeEquivalentTo([
            $"{folder}/{baseName}.mp3",
            $"{folder}/{baseName}.flac",
            $"{folder}/{baseName}.jpg",
            $"{otherFolder ?? folder}/Other.mp3",
            "Mix/First.mp3",
            "Mix/Last.mp3",
        ]);
        (await db.Favorites
                .Where(favorite => favorite.TrackId == data.SongId)
                .Select(favorite => favorite.UserId)
                .ToListAsync())
            .Should().BeEquivalentTo([data.First.Id, data.Second.Id]);
        (await db.TrackRatings
                .Where(rating => rating.TrackId == data.SongId)
                .Select(rating => new { rating.UserId, rating.Rating })
                .ToListAsync())
            .Should().BeEquivalentTo([
                new { UserId = data.First.Id, Rating = 5 },
                new { UserId = data.Second.Id, Rating = 3 },
            ]);
        (await db.PlayHistory.CountAsync(play => play.TrackId == data.SongId)).Should().Be(3);
        (await db.PlaylistEntries
                .Where(entry => entry.PlaylistId == data.PlaylistId)
                .OrderBy(entry => entry.Position)
                .Select(entry => entry.TrackId)
                .ToListAsync())
            .Should().Equal(data.TrackIds["First"], data.SongId, data.TrackIds["Last"]);
        (await db.OnlineCovers.Select(cover => new { cover.Id, cover.TrackId }).ToListAsync())
            .Should().BeEquivalentTo([new { Id = data.OnlineCoverId, TrackId = (Guid?)data.SongId }]);
        (await db.LyricsDownloads.Select(lyrics => lyrics.TrackId).ToListAsync()).Should().Equal(data.SongId);
        List<Guid> queue = await db.PlaybackStates
            .Where(state => state.UserId == data.Second.Id)
            .Select(state => state.TrackIds)
            .SingleAsync();
        queue.Should().Equal(data.TrackIds["First"], data.SongId, data.TrackIds["Last"]);
        (await db.Tracks.CountAsync(track => queue.Contains(track.Id))).Should().Be(3);
    }

    /// <summary>
    /// Moves the files of the song <c>Song</c> of <see cref="CreateSongsWithDataAsync"/> into another folder.
    /// </summary>
    private void MoveSong(string folder, string newFolder)
    {
        Directory.CreateDirectory(_media.Combine(newFolder));
        foreach (string extension in new[] { "mp3", "flac", "jpg" })
        {
            File.Move(_media.Combine($"{folder}/Song.{extension}"), _media.Combine($"{newFolder}/Song.{extension}"));
        }
    }

    private async Task ClearReplacedFilesAsync()
    {
        await using WaveMpDbContext db = _database.CreateDbContext();
        await db.ReplacedPictures.ExecuteDeleteAsync();
        await db.ReplacedLyricsFiles.ExecuteDeleteAsync();
    }

    private async Task<Guid> AddReplacedLyricsAsync(string folder, string name)
    {
        await using WaveMpDbContext db = _database.CreateDbContext();
        ReplacedLyricsFile file = new()
        {
            Id = Guid.CreateVersion7(),
            SourceId = MediaSource.DefaultId,
            DirectoryPath = folder,
            FileName = name,
            CopyPath = Guid.NewGuid().ToString("N") + "/" + name,
            Size = 10,
            Sha256 = new string('c', 64),
            ReplacedAt = _day,
        };
        db.ReplacedLyricsFiles.Add(file);
        await db.SaveChangesAsync();
        return file.Id;
    }

    private async Task<Guid> AddReplacedPictureAsync(string folder, string name)
    {
        await using WaveMpDbContext db = _database.CreateDbContext();
        ReplacedPicture picture = new()
        {
            Id = Guid.CreateVersion7(),
            SourceId = MediaSource.DefaultId,
            DirectoryPath = folder,
            FileName = name,
            CopyPath = Guid.NewGuid().ToString("N") + "/" + name,
            Size = 10,
            Sha256 = new string('d', 64),
            ReplacedAt = _day,
        };
        db.ReplacedPictures.Add(picture);
        await db.SaveChangesAsync();
        return picture.Id;
    }

    /// <summary>
    /// The place of every kept copy of a replaced picture or lyrics file, by its id.
    /// </summary>
    private async Task<Dictionary<Guid, string>> ReplacedPlacesAsync()
    {
        await using WaveMpDbContext db = _database.CreateDbContext();
        Dictionary<Guid, string> places = await db.ReplacedPictures
            .ToDictionaryAsync(row => row.Id, row => row.DirectoryPath + "/" + row.FileName);
        foreach (ReplacedLyricsFile file in await db.ReplacedLyricsFiles.ToListAsync())
        {
            places[file.Id] = file.DirectoryPath + "/" + file.FileName;
        }

        return places;
    }

    private void CopyMedia(string relativePath, string newRelativePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_media.Combine(newRelativePath))!);
        File.Copy(_media.Combine(relativePath), _media.Combine(newRelativePath));
    }

    /// <summary>
    /// Gives the song (the one in <paramref name="folder"/>, if given) a favorite, a rating, a play and a place in a
    /// playlist of a new profile. Returns the profile and the id of the song.
    /// </summary>
    private async Task<(User User, Guid TrackId)> GiveSimpleSongDataAsync(string? folder = null)
    {
        await using WaveMpDbContext db = _database.CreateDbContext();
        Track song = await db.Tracks.AsNoTracking()
            .SingleAsync(track => folder == null || track.DirectoryPath == folder);
        LibrarySeed seed = new();
        User user = seed.User();
        seed.Favorite(user, song, _day);
        seed.Rating(user, song, 5);
        seed.Play(user, song, _day);
        seed.Playlist(user, "Road", song);
        await seed.SaveAsync(db);
        _users.Add(user.Id);
        return (user, song.Id);
    }

    /// <summary>
    /// Expects a new song in each of the folders and none of the data of <see cref="GiveSimpleSongDataAsync"/> left:
    /// it went with the old song, as for every song that is removed.
    /// </summary>
    private async Task ExpectNewSongsWithoutDataAsync(User user, Guid oldId, params string[] folders)
    {
        await using WaveMpDbContext db = _database.CreateDbContext();
        List<Track> tracks = await db.Tracks.ToListAsync();

        // Every leftover is reported, not only the first one.
        using AssertionScope scope = new();
        tracks.Select(track => track.DirectoryPath).Should().BeEquivalentTo(folders);
        tracks.Select(track => track.Id).Should().NotContain(oldId);
        (await db.Favorites.CountAsync(favorite => favorite.UserId == user.Id)).Should().Be(0);
        (await db.TrackRatings.CountAsync(rating => rating.UserId == user.Id)).Should().Be(0);
        (await db.PlayHistory.CountAsync(play => play.UserId == user.Id)).Should().Be(0);
        (await db.PlaylistEntries.CountAsync(entry => entry.Playlist!.UserId == user.Id)).Should().Be(0);
    }

    private static Task<List<(Guid UserId, Guid AlbumId, DateTimeOffset CreatedAt)>> FavoritesAsync(
        WaveMpDbContext db,
        AlbumData data)
    {
        return FavoritesAsync(db, data.First, data.Second);
    }

    private static async Task<List<(Guid UserId, Guid AlbumId, DateTimeOffset CreatedAt)>> FavoritesAsync(
        WaveMpDbContext db,
        params User[] users)
    {
        Guid[] ids = [.. users.Select(user => user.Id)];
        return [.. (await db.Favorites
                .Where(favorite => ids.Contains(favorite.UserId))
                .OrderBy(favorite => favorite.CreatedAt)
                .ToListAsync())
            .Select(favorite => (favorite.UserId, favorite.AlbumId!.Value, favorite.CreatedAt))];
    }

    private static Task SetAlbumAsync(
        WaveMpDbContext db,
        Guid albumId,
        DateTimeOffset firstSeenAt)
    {
        return db.Albums.Where(album => album.Id == albumId).ExecuteUpdateAsync(setters => setters
            .SetProperty(album => album.FirstSeenAt, firstSeenAt));
    }

    /// <summary>
    /// The album of the songs of a folder, or none when they have none; fails when they are on several albums.
    /// </summary>
    private static Task<Guid?> AlbumOfFolderAsync(WaveMpDbContext db, string directoryPath)
    {
        return db.Tracks
            .Where(track => track.DirectoryPath == directoryPath)
            .Select(track => track.AlbumId)
            .Distinct()
            .SingleAsync();
    }

    private static Favorite AlbumFavorite(User user, Guid albumId, DateTimeOffset createdAt)
    {
        return new Favorite
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            Type = FavoriteType.Album,
            AlbumId = albumId,
            CreatedAt = createdAt,
        };
    }

    private static Favorite ArtistFavorite(User user, Guid artistId, DateTimeOffset createdAt)
    {
        return new Favorite
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            Type = FavoriteType.Artist,
            ArtistId = artistId,
            CreatedAt = createdAt,
        };
    }

    /// <summary>
    /// A list and a radio in the player of the profile, both started from the album or artist.
    /// </summary>
    private static PlaybackState PlaybackStateOf(User user, PlaybackSourceKind sourceKind, Guid sourceId)
    {
        return new PlaybackState
        {
            UserId = user.Id,
            TrackIds = [Guid.NewGuid()],
            CurrentIndex = 0,
            PositionMilliseconds = 0,
            Shuffle = false,
            Repeat = RepeatMode.Off,
            SourceKind = sourceKind,
            SourceId = sourceId,
            RadioKind = sourceKind == PlaybackSourceKind.Album ? PlaybackRadioKind.Album : PlaybackRadioKind.Artist,
            RadioSeedId = sourceId,
            DeviceId = "device",
            DeviceName = "Device",
            ChangedAt = _day,
        };
    }

    private static ArtistPicture ArtistPictureOf(Guid id, Guid artistId, ArtistPictureKind kind)
    {
        return new ArtistPicture
        {
            Id = id,
            ArtistId = artistId,
            Kind = kind,
            CreatedAt = _day,
            Width = 1000,
            Height = 1000,
            Provider = kind == ArtistPictureKind.Online ? ArtistPictureProvider.Wikimedia : null,
        };
    }

    /// <summary>
    /// The relative path of the picture in the folder of the artist, or <c>null</c> without one.
    /// </summary>
    private static Task<string?> LocalPictureFileOfAsync(WaveMpDbContext db, string artistName)
    {
        return db.Artists
            .Where(artist => artist.Name == artistName)
            .Select(artist => artist.LocalPictureFile == null ? null : artist.LocalPictureFile.RelativePath)
            .SingleAsync();
    }

    private static Task<Guid> ArtistIdAsync(WaveMpDbContext db, string name)
    {
        return db.Artists.Where(artist => artist.Name == name).Select(artist => artist.Id).SingleAsync();
    }

    private static Task SetArtistFirstSeenAsync(WaveMpDbContext db, Guid artistId, DateTimeOffset firstSeenAt)
    {
        return db.Artists
            .Where(artist => artist.Id == artistId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(artist => artist.FirstSeenAt, firstSeenAt));
    }

    /// <summary>
    /// The artist favorites of the profiles, by their time.
    /// </summary>
    private static async Task<List<(Guid UserId, Guid ArtistId, DateTimeOffset CreatedAt)>> ArtistFavoritesAsync(
        WaveMpDbContext db,
        params User[] users)
    {
        Guid[] ids = [.. users.Select(user => user.Id)];
        return [.. (await db.Favorites
                .Where(favorite => ids.Contains(favorite.UserId) && favorite.ArtistId != null)
                .OrderBy(favorite => favorite.CreatedAt)
                .ToListAsync())
            .Select(favorite => (favorite.UserId, favorite.ArtistId!.Value, favorite.CreatedAt))];
    }

    private static async Task<List<(Guid FromArtistId, Guid ToArtistId, int TrackCount)>> ArtistMovesAsync(
        WaveMpDbContext db)
    {
        return [.. (await db.ArtistMoves.ToListAsync())
            .Select(move => (move.FromArtistId, move.ToArtistId, move.TrackCount))];
    }

    /// <summary>
    /// The album or artist the list in the player of the profile was started from; the radio in the player, started
    /// from the same one, follows it as well.
    /// </summary>
    private static async Task<Guid?> SourceOfPlaybackAsync(WaveMpDbContext db, User user)
    {
        var state = await db.PlaybackStates
            .Where(state => state.UserId == user.Id)
            .Select(state => new { state.SourceId, state.RadioSeedId })
            .SingleAsync();
        state.RadioSeedId.Should().Be(state.SourceId, "the radio follows its album or artist like the list");
        return state.SourceId;
    }

    private static OnlineCover OnlineCoverOf(Guid id, Guid albumId)
    {
        return new OnlineCover
        {
            Id = id,
            AlbumId = albumId,
            FileName = id + ".jpg",
            MimeType = "image/jpeg",
            Size = 1000,
            ReleaseId = Guid.NewGuid(),
            CreatedAt = _day,
        };
    }

    private static Task<Track> LoadTrackAsync(WaveMpDbContext db, string normalizedBaseName)
    {
        return db.Tracks
            .Include(track => track.Files)
            .Include(track => track.Genre)
            .Include(track => track.Covers).ThenInclude(cover => cover.MediaFile)
            .SingleAsync(track => track.NormalizedBaseName == normalizedBaseName);
    }

    private static Task<Album> LoadAlbumAsync(WaveMpDbContext db, string title)
    {
        return db.Albums
            .Include(album => album.Tracks)
            .Include(album => album.AlbumArtist)
            .Include(album => album.Covers).ThenInclude(cover => cover.MediaFile)
            .SingleAsync(album => album.Title == title);
    }

    private static async Task<List<string>> PrimaryAsync(WaveMpDbContext db, string normalizedBaseName)
    {
        return await db.MediaFiles
            .Where(file => file.NormalizedBaseName == normalizedBaseName && file.IsPrimary)
            .Select(file => file.FileName)
            .ToListAsync();
    }

    private async Task<DateTimeOffset> FirstSeenAsync(string normalizedBaseName)
    {
        await using WaveMpDbContext db = _database.CreateDbContext();
        return await db.Tracks
            .Where(track => track.NormalizedBaseName == normalizedBaseName)
            .Select(track => track.FirstSeenAt)
            .SingleAsync();
    }

    private async Task<ScanResult> ScanAsync(
        ScanScope? scope = null,
        ServiceProvider? services = null,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope serviceScope = (services ?? _services).CreateAsyncScope();
        ILibraryScanner scanner = serviceScope.ServiceProvider.GetRequiredService<ILibraryScanner>();
        return await scanner.ScanAsync(scope ?? ScanScope.Full, Guid.NewGuid(), cancellationToken);
    }

    private async Task UpdatePlaceholderGenresAsync(IReadOnlyList<string> genres)
    {
        await using AsyncServiceScope serviceScope = _services.CreateAsyncScope();
        LibrarySettingsResult result = await serviceScope.ServiceProvider
            .GetRequiredService<ILibrarySettingsService>()
            .UpdateAsync(new UpdateLibrarySettingsCommand(PlaceholderGenres: genres));
        result.Errors.Should().BeEmpty();
    }

    private static async Task<string?> GenreOfAsync(WaveMpDbContext db, string title)
    {
        return await db.Tracks
            .Where(track => track.Title == title)
            .Select(track => track.Genre == null ? null : track.Genre.Name)
            .SingleAsync();
    }

    private async Task<bool> RefreshAsync(string folder, params string[] changedFiles)
    {
        await using AsyncServiceScope serviceScope = _services.CreateAsyncScope();
        ILibraryScanner scanner = serviceScope.ServiceProvider.GetRequiredService<ILibraryScanner>();
        return await scanner.RefreshFolderAsync(MediaSource.DefaultId, folder, changedFiles);
    }

    /// <summary>
    /// Writes the file again with other tags and a later change time, so a scan sees the change for sure.
    /// </summary>
    private async Task ChangeAudioAsync(string relativePath, TestTags tags)
    {
        await AudioAsync(relativePath, tags: tags);
        File.SetLastWriteTimeUtc(_media.Combine(relativePath), DateTime.UtcNow.AddMinutes(1));
    }

    private Task AudioAsync(
        string relativePath,
        AudioFormat format = AudioFormat.Mp3,
        TestTags? tags = null,
        int? bitrate = null,
        int? sampleRate = null,
        int? bitDepth = null)
    {
        return TestMediaGenerator.CreateAudioAsync(
            _media.Combine(relativePath),
            format,
            tags,
            bitrate,
            sampleRate,
            bitDepth);
    }

    /// <summary>
    /// Sets a field of the Vorbis comment of a FLAC file with TagLib#, e.g. the several values of ARTISTS.
    /// </summary>
    private void SetXiphField(string relativePath, string name, params string[] values)
    {
        using var file = TagLib.File.Create(_media.Combine(relativePath));
        ((TagLib.Ogg.XiphComment)file.GetTag(TagLib.TagTypes.Xiph, true)).SetField(name, values);
        file.Save();
    }

    private static async Task<List<(string Name, ArtistRole Role)>> CreditsAsync(WaveMpDbContext db, Guid trackId)
    {
        var credits = await db.TrackArtistCredits
            .Where(credit => credit.TrackId == trackId)
            .OrderBy(credit => credit.Position)
            .Select(credit => new { credit.Artist!.Name, credit.Role })
            .ToListAsync();
        return [.. credits.Select(credit => (credit.Name, credit.Role))];
    }

    /// <summary>
    /// Sets the ID3 frame TCMP with TagLib#, since ffmpeg writes the compilation flag of MP3 files only as a user text
    /// frame.
    /// </summary>
    private void SetTcmpFrame(string relativePath)
    {
        using var file = TagLib.File.Create(_media.Combine(relativePath));
        ((TagLib.Id3v2.Tag)file.GetTag(TagLib.TagTypes.Id3v2, true)).IsCompilation = true;
        file.Save();
    }

    private Task VideoAsync(string relativePath, int width, int height)
    {
        VideoFormat format = relativePath.EndsWith(".mkv", StringComparison.Ordinal)
            ? VideoFormat.Mkv
            : VideoFormat.Mp4;
        return TestMediaGenerator.CreateVideoAsync(_media.Combine(relativePath), format, width, height);
    }

    private Task ImageAsync(string relativePath, int width, int height)
    {
        return TestMediaGenerator.CreateImageAsync(_media.Combine(relativePath), width, height);
    }

    /// <summary>
    /// Adds a source to the database and lets the catalog of <see cref="_services"/> see it.
    /// </summary>
    private async Task<MediaSource> AddSourceAsync(string name, string path)
    {
        MediaSource source = new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Path = Path.GetFullPath(path),
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            db.MediaSources.Add(source);
            await db.SaveChangesAsync();
        }

        await _services.GetRequiredService<IMediaSourceCatalog>().RefreshAsync();
        return source;
    }

    private async Task SetActiveAsync(Guid sourceId, bool isActive)
    {
        await using (WaveMpDbContext db = _database.CreateDbContext())
        {
            await db.MediaSources
                .Where(source => source.Id == sourceId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(source => source.IsActive, isActive));
        }

        await _services.GetRequiredService<IMediaSourceCatalog>().RefreshAsync();
    }

    /// <param name="mediaPath">The folder of the built-in media source.</param>
    /// <param name="configure">Changes the services after they are registered, e.g. to replace one.</param>
    private static ServiceProvider CreateServices(string mediaPath, Action<IServiceCollection>? configure = null)
    {
        Dictionary<string, string?> settings = TestDatabaseSettings.ToConfiguration(DatabaseName);
        settings["MEDIA_PATH"] = mediaPath;
        settings["Metadata:FfprobePath"] = FfmpegTool.FfprobePath;
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        ServiceCollection services = new();
        services.AddSingleton(configuration);
        services.AddLogging();
        services.AddWaveMpData();
        services.AddWaveMpSettings();
        services.AddWaveMpMetadata();
        services.AddWaveMpJobs();
        services.AddWaveMpScanning();
        configure?.Invoke(services);
        return services.BuildServiceProvider();
    }

    /// <summary>
    /// The profiles and the online cover of <see cref="GiveAlbumDataAsync"/>.
    /// </summary>
    private sealed record AlbumData(User First, User Second, Guid OnlineCoverId);

    /// <summary>
    /// The profiles and the artist of <see cref="GiveArtistDataAsync"/>.
    /// </summary>
    private sealed record ArtistData(
        User First,
        User Second,
        Guid OldArtistId,
        Guid UploadedPictureId,
        Guid OnlinePictureId,
        Guid MusicBrainzArtistId);

    /// <summary>
    /// The profiles, the ids of all songs by their title, and the ids of the MP3 file, the online cover and the
    /// playlist of <see cref="GiveSongDataAsync"/>.
    /// </summary>
    private sealed record SongData(
        User First,
        User Second,
        Guid SongId,
        IReadOnlyDictionary<string, Guid> TrackIds,
        Guid Mp3FileId,
        Guid OnlineCoverId,
        Guid PlaylistId);

    /// <summary>
    /// The progress of a scan that cancels the scan once it has written its first folder.
    /// </summary>
    private sealed class CancelAfterFirstFolder(CancellationTokenSource cancellation) : IScanProgressTracker
    {
        public int DirectoriesProcessed { get; private set; }

        public ScanProgress? Get(Guid runId)
        {
            return null;
        }

        public void Start(Guid runId)
        {
        }

        public void Discovered(int directories, int files)
        {
        }

        public void Planned(int directoriesToProcess, int filesToRead)
        {
        }

        public void FileRead()
        {
        }

        public void DirectoryProcessed()
        {
            DirectoriesProcessed++;
            cancellation.Cancel();
        }

        public void CleaningUp()
        {
        }

        public void Complete(Guid runId)
        {
        }
    }

    /// <summary>
    /// Counts the database commands Entity Framework Core runs.
    /// </summary>
    private sealed class CommandCounter : ILoggerProvider
    {
        private int _count;

        public int Count => Volatile.Read(ref _count);

        public void Reset()
        {
            Interlocked.Exchange(ref _count, 0);
        }

        public ILogger CreateLogger(string categoryName)
        {
            return new Logger(this);
        }

        public void Dispose()
        {
        }

        private sealed class Logger(CommandCounter counter) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull
            {
                return null;
            }

            public bool IsEnabled(LogLevel logLevel)
            {
                return true;
            }

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (eventId.Id == RelationalEventId.CommandExecuted.Id)
                {
                    Interlocked.Increment(ref counter._count);
                }
            }
        }
    }
}
