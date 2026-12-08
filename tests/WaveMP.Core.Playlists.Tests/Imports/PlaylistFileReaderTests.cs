using System.Text;
using AwesomeAssertions;
using WaveMP.Core.Playlists.Imports;

namespace WaveMP.Core.Playlists.Tests.Imports;

[TestFixture]
public class PlaylistFileReaderTests
{
    [Test]
    public void Read_ExtendedM3u_ReadsNameArtistTitleDurationAndPath()
    {
        const string Text = """
            #EXTM3U
            #PLAYLIST:Road Trip
            #EXTINF:215,K.Flay - Blood in the Cut
            C:\Music\K.Flay\Solutions\01 - Blood in the Cut.mp3
            #EXTINF:-1,Title Only
            #EXTALB:Some Album
            relative/Unknown.flac

            # a comment
            /music/Beta Singer/02. Ballad.m4a
            """;

        PlaylistFileResult result = Read(Text, "trip.m3u8");

        result.Status.Should().Be(PlaylistFileStatus.Ok);
        result.File!.Format.Should().Be(PlaylistFileFormat.M3u);
        ImportedPlaylist playlist = result.File.Playlists.Should().ContainSingle().Subject;
        playlist.Name.Should().Be("Road Trip");
        playlist.Songs.Should().BeEquivalentTo(
        [
            new ImportedSong(
                "Blood in the Cut",
                ["K.Flay"],
                null,
                TimeSpan.FromSeconds(215),
                @"C:\Music\K.Flay\Solutions\01 - Blood in the Cut.mp3"),
            new ImportedSong("Title Only", [], "Some Album", null, "relative/Unknown.flac"),
            new ImportedSong("Ballad", [], null, null, "/music/Beta Singer/02. Ballad.m4a"),
        ]);
    }

    [Test]
    public void Read_PlainM3uInLatin1_UsesTheFileNameAsNameAndDecodesUmlauts()
    {
        byte[] content = Encoding.Latin1.GetBytes("Die Ärzte - Grüße.mp3\r\nhttp://example.invalid/stream\r\n");

        PlaylistFileResult result = PlaylistFileReader.Read(content, "Meine Liste.m3u", 10, 100);

        ImportedPlaylist playlist = result.File!.Playlists.Single();
        playlist.Name.Should().Be("Meine Liste");
        playlist.Songs[0].Should().BeEquivalentTo(
            new ImportedSong("Grüße", ["Die Ärzte"], null, null, "Die Ärzte - Grüße.mp3"));
        playlist.Songs[1].Title.Should().Be("stream");
    }

    [Test]
    public void Read_CsvOfAPlaylistExportTool_FindsTheColumnsByTheirNames()
    {
        const string Text = """"
            "Track URI","Track Name","Artist Name(s)","Album Name","Track Duration (ms)"
            "t:1","Get Lucky (feat. Pharrell Williams)","Daft Punk, Pharrell Williams","RAM","369626"
            "t:2","Say ""Hello""","Adele","25","295493"
            """";

        PlaylistFileResult result = Read(Text, "Liked Songs.csv");

        result.File!.Format.Should().Be(PlaylistFileFormat.Csv);
        ImportedPlaylist playlist = result.File.Playlists.Single();
        playlist.Name.Should().Be("Liked Songs");
        playlist.Songs.Should().BeEquivalentTo(
        [
            new ImportedSong(
                "Get Lucky (feat. Pharrell Williams)",
                ["Daft Punk, Pharrell Williams"],
                "RAM",
                TimeSpan.FromMilliseconds(369626)),
            new ImportedSong("Say \"Hello\"", ["Adele"], "25", TimeSpan.FromMilliseconds(295493)),
        ]);
    }

    [Test]
    public void Read_CsvWithSemicolonsAndPlaylistColumn_SplitsIntoPlaylistsInTheirOrder()
    {
        const string Text = """
            Playlist name;Track name;Artist name;Album;Duration
            Party;Song A;Artist A;;3:05
            Chill;Song B;Artist B;Album B;
            Party;Song C;;;1:02:03
            """;

        PlaylistFileResult result = Read(Text, "export.csv");

        result.File!.Playlists.Select(playlist => playlist.Name).Should().Equal("Party", "Chill");
        result.File.Playlists[0].Songs.Select(song => (song.Title, song.Duration)).Should().Equal(
            ("Song A", TimeSpan.FromSeconds(185)),
            ("Song C", new TimeSpan(1, 2, 3)));
        result.File.Playlists[0].Songs[1].Artists.Should().BeEmpty();
        result.File.Playlists[1].Songs.Single().Album.Should().Be("Album B");
    }

    [Test]
    public void Read_AppleMusicLibraryExport_ReadsTheOwnPlaylistsWithTheirSongs()
    {
        const string Text = """
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple Computer//DTD PLIST 1.0//EN" "PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
                <key>Major Version</key><integer>1</integer>
                <key>Tracks</key>
                <dict>
                    <key>101</key>
                    <dict>
                        <key>Track ID</key><integer>101</integer>
                        <key>Name</key><string>Blood in the Cut</string>
                        <key>Artist</key><string>K.Flay</string>
                        <key>Album</key><string>Solutions</string>
                        <key>Total Time</key><integer>215000</integer>
                        <key>Compilation</key><true/>
                        <key>Location</key><string>file:///M/K.Flay/01%20Blood.m4a</string>
                    </dict>
                    <key>102</key>
                    <dict>
                        <key>Name</key><string>Gr&#252;&#223;e</string>
                        <key>Artist</key><string>Die &#196;rzte</string>
                        <key>Date Added</key><date>2020-01-01T00:00:00Z</date>
                    </dict>
                </dict>
                <key>Playlists</key>
                <array>
                    <dict><key>Name</key><string>Library</string><key>Master</key><true/>
                        <key>Playlist Items</key><array>
                            <dict><key>Track ID</key><integer>101</integer></dict>
                        </array></dict>
                    <dict><key>Name</key><string>Music</string><key>Distinguished Kind</key><integer>4</integer>
                        <key>Playlist Items</key><array>
                            <dict><key>Track ID</key><integer>101</integer></dict>
                        </array></dict>
                    <dict><key>Name</key><string>Folder</string><key>Folder</key><true/></dict>
                    <dict><key>Name</key><string>Favourites</string>
                        <key>Playlist Items</key><array>
                            <dict><key>Track ID</key><integer>102</integer></dict>
                            <dict><key>Track ID</key><integer>999</integer></dict>
                            <dict><key>Track ID</key><integer>101</integer></dict>
                        </array></dict>
                    <dict><key>Name</key><string>Empty</string><key>Playlist Items</key><array/></dict>
                </array>
            </dict>
            </plist>
            """;

        PlaylistFileResult result = Read(Text, "Library.xml");

        result.File!.Format.Should().Be(PlaylistFileFormat.AppleMusicLibrary);
        ImportedPlaylist playlist = result.File.Playlists.Should().ContainSingle().Subject;
        playlist.Name.Should().Be("Favourites");
        playlist.Songs.Should().BeEquivalentTo(
        [
            new ImportedSong("Grüße", ["Die Ärzte"]),
            new ImportedSong(
                "Blood in the Cut",
                ["K.Flay"],
                "Solutions",
                TimeSpan.FromSeconds(215),
                "file:///M/K.Flay/01%20Blood.m4a"),
        ]);
    }

    [TestCase("just some text\nwithout columns", "notes.txt", PlaylistFileStatus.Unrecognized)]
    [TestCase("<plist><dict><key>Tracks</key><dict>", "broken.xml", PlaylistFileStatus.Unrecognized)]
    [TestCase("#EXTM3U\n# nothing else\n", "empty.m3u", PlaylistFileStatus.Empty)]
    [TestCase("Title,Artist\n", "header.csv", PlaylistFileStatus.Empty)]
    public void Read_FileWithoutSongs_ReturnsItsStatus(string text, string fileName, PlaylistFileStatus status)
    {
        Read(text, fileName).Status.Should().Be(status);
    }

    [Test]
    public void Read_MoreSongsOrPlaylistsThanAllowed_IsTooLarge()
    {
        string text = "#EXTM3U\n" + string.Concat(Enumerable.Range(1, 5).Select(index => $"Song {index}.mp3\n"));

        PlaylistFileReader.Read(Encoding.UTF8.GetBytes(text), "a.m3u", 10, 4).Status
            .Should().Be(PlaylistFileStatus.TooLarge);
        PlaylistFileReader.Read(Encoding.UTF8.GetBytes(text), "a.m3u", 10, 5).Status
            .Should().Be(PlaylistFileStatus.Ok);
    }

    [Test]
    public void Read_VeryLongPlaylistName_IsCutToTheLengthOfANAme()
    {
        string text = "#EXTM3U\n#PLAYLIST:" + new string('x', 300) + "\nSong.mp3\n";

        Read(text, "a.m3u").File!.Playlists.Single().Name.Should().HaveLength(100);
    }

    private static PlaylistFileResult Read(string text, string fileName)
    {
        return PlaylistFileReader.Read(Encoding.UTF8.GetBytes(text), fileName, 500, 100_000);
    }
}
