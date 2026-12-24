using AwesomeAssertions;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Testing.Libraries;

namespace WaveMP.Core.Playlists.Tests.Imports;

[TestFixture]
public class AppleMusicLibraryParserTests
{
    private static readonly DateTimeOffset _added = new(2015, 3, 4, 18, 20, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _played = new(2026, 11, 30, 21, 5, 9, TimeSpan.Zero);

    [Test]
    public void ParseLibrary_Export_ReadsSongsWithRatingsPlaysAndDatesAdded()
    {
        string text = new AppleMusicLibraryFile()
            .AddTrack(
                101,
                "Blood in the Cut",
                "K.Flay",
                "Life as a Dog",
                215_000,
                rating: 80,
                playCount: 42,
                lastPlayed: _played,
                added: _added)
            .AddTrack(102, "Unrated", "Someone")
            .ToXml();

        AppleMusicLibrary library = AppleMusicLibraryParser.ParseLibrary(text)!;

        library.Tracks.Should().HaveCount(2);
        AppleMusicTrack track = library.Tracks[0];
        track.Id.Should().Be(101);
        track.Song.Title.Should().Be("Blood in the Cut");
        track.Song.Artists.Should().Equal("K.Flay");
        track.Song.Album.Should().Be("Life as a Dog");
        track.Song.Duration.Should().Be(TimeSpan.FromMilliseconds(215_000));
        track.Song.Path.Should().Be(
            "file:///Users/someone/Music/iTunes/iTunes%20Media/Music/"
            + "K.Flay/Life%20as%20a%20Dog/Blood%20in%20the%20Cut.m4a");
        track.IsMusic.Should().BeTrue();
        track.Rating.Should().Be(4);
        track.PlayCount.Should().Be(42);
        track.LastPlayedAt.Should().Be(_played);
        track.AddedAt.Should().Be(_added);
        AppleMusicTrack unrated = library.Tracks[1];
        (unrated.Rating, unrated.PlayCount, unrated.LastPlayedAt, unrated.AddedAt)
            .Should().Be(((int?)null, 0, (DateTimeOffset?)null, (DateTimeOffset?)null));
    }

    [TestCase(100, false, 5)]
    [TestCase(20, false, 1)]
    [TestCase(50, false, 3)]
    [TestCase(0, false, null)]
    [TestCase(60, true, null)]
    public void ParseLibrary_Rating_IsReadInStarsAndARatingOfTheAlbumIsLeftOut(
        int rating,
        bool computed,
        int? stars)
    {
        string text = new AppleMusicLibraryFile()
            .AddTrack(1, "Song", "Artist", rating: rating, ratingComputed: computed)
            .ToXml();

        AppleMusicLibraryParser.ParseLibrary(text)!.Tracks.Single().Rating.Should().Be(stars);
    }

    [TestCase("Podcast")]
    [TestCase("Movie")]
    [TestCase("TV Show")]
    [TestCase("iTunesU")]
    public void ParseLibrary_NoMusic_IsMarked(string key)
    {
        string text = new AppleMusicLibraryFile()
            .AddTrack(1, "Episode", "Host", kindKey: key)
            .ToXml();

        AppleMusicLibraryParser.ParseLibrary(text)!.Tracks.Single().IsMusic.Should().BeFalse();
    }

    [Test]
    public void ParseLibrary_Playlists_KeepsTheOwnPlaylistsWithTheIdsOfTheirSongs()
    {
        string text = new AppleMusicLibraryFile()
            .AddTrack(1, "First", "A")
            .AddTrack(2, "Second", "B")
            .AddPlaylist("Road Trip", 2, 1, 2, 99)
            .AddPlaylist("A Folder", "<key>Folder</key><true/>", 1)
            .AddPlaylist("Hidden", "<key>Visible</key><false/>", 1)
            .AddPlaylist("Empty")
            .ToXml();

        AppleMusicLibrary library = AppleMusicLibraryParser.ParseLibrary(text)!;

        AppleMusicPlaylist playlist = library.Playlists.Should().ContainSingle().Subject;
        playlist.Name.Should().Be("Road Trip");
        playlist.TrackIds.Should().Equal(2, 1, 2);
    }

    [Test]
    public void ParseLibrary_BrokenFile_ReturnsNull()
    {
        AppleMusicLibraryParser.ParseLibrary("<plist><dict><key>Tracks</key><dict>").Should().BeNull();
    }
}
