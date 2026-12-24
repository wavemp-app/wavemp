using System.Text;
using AwesomeAssertions;
using WaveMP.Core.Playlists.Imports;

namespace WaveMP.Core.Playlists.Tests.Imports.Formats;

/// <summary>
/// The playlist formats of classic players, read by <see cref="PlaylistFileReader"/> by their content. The files are
/// synthetic and follow the structure the players write.
/// </summary>
[TestFixture]
public class FixedFormatTests
{
    [Test]
    public void Read_WplOfWindowsMediaPlayer_ReadsTitleAndSongsByTheirAttributesOrFileNames()
    {
        const string Text = """
            <?wpl version="1.0"?>
            <smil>
              <head>
                <meta name="Generator" content="Microsoft Windows Media Player -- 12.0.19041.1"/>
                <title>Road Trip</title>
              </head>
              <body>
                <seq>
                  <media src="..\Music\K.Flay\Solutions\01 Blood in the Cut.mp3" tid="{1}"
                    trackTitle="Blood in the Cut" trackArtist="K.Flay" albumTitle="Solutions" duration="215000"/>
                  <media src="..\Music\Beta Singer - Ballad.wma"/>
                </seq>
              </body>
            </smil>
            """;

        PlaylistFileResult result = Read(Text, "trip.wpl");

        result.File!.Format.Should().Be(PlaylistFileFormat.Wpl);
        ImportedPlaylist playlist = result.File.Playlists.Single();
        playlist.Name.Should().Be("Road Trip");
        playlist.Songs.Should().BeEquivalentTo(
        [
            new ImportedSong(
                "Blood in the Cut",
                ["K.Flay"],
                "Solutions",
                TimeSpan.FromSeconds(215),
                @"..\Music\K.Flay\Solutions\01 Blood in the Cut.mp3"),
            new ImportedSong("Ballad", ["Beta Singer"], null, null, @"..\Music\Beta Singer - Ballad.wma"),
        ]);
    }

    [Test]
    public void Read_ZplOfZune_IsRecognizedByItsProcessingInstruction()
    {
        const string Text = """
            <?zpl version="2.0"?>
            <smil>
              <head><title>Zune Mix</title></head>
              <body><seq>
                <media src="C:\Music\Song.mp3" albumTitle="Album" albumArtist="Band" trackTitle="Song"
                  duration="180500"/>
              </seq></body>
            </smil>
            """;

        PlaylistFileResult result = Read(Text, "mix.xml");

        result.File!.Format.Should().Be(PlaylistFileFormat.Zpl);
        ImportedSong song = result.File.Playlists.Single().Songs.Single();
        song.Should().BeEquivalentTo(
            new ImportedSong("Song", ["Band"], "Album", TimeSpan.FromMilliseconds(180500), @"C:\Music\Song.mp3"));
    }

    [Test]
    public void Read_SmilWithoutProcessingInstruction_TakesTheExtensionForZune()
    {
        const string Text = "<smil><body><seq><media src=\"a.mp3\"/></seq></body></smil>";

        Read(Text, "old.zpl").File!.Format.Should().Be(PlaylistFileFormat.Zpl);
        Read(Text, "old.wpl").File!.Format.Should().Be(PlaylistFileFormat.Wpl);
    }

    [Test]
    public void Read_AsxInAnySpelling_ReadsEntriesWithAuthorDurationAndAlbum()
    {
        const string Text = """
            <ASX VERSION="3.0">
              <TITLE>Evening</TITLE>
              <Entry>
                <Title>Grüße</Title>
                <Author>Die Ärzte</Author>
                <Ref HREF="file:///M:/Die%20Arzte/Gruesse.mp3"/>
                <Duration value="00:03:25.5"/>
                <Param Name="WM/AlbumTitle" Value="Geräusch"/>
              </Entry>
              <entry><ref href="http://example.invalid/Some%20Stream.mp3"/></entry>
            </ASX>
            """;

        PlaylistFileResult result = Read(Text, "evening.asx");

        result.File!.Format.Should().Be(PlaylistFileFormat.Asx);
        ImportedPlaylist playlist = result.File.Playlists.Single();
        playlist.Name.Should().Be("Evening");
        playlist.Songs[0].Should().BeEquivalentTo(new ImportedSong(
            "Grüße",
            ["Die Ärzte"],
            "Geräusch",
            TimeSpan.FromSeconds(205.5),
            "file:///M:/Die%20Arzte/Gruesse.mp3"));
        playlist.Songs[1].Title.Should().Be("Some Stream");
    }

    [Test]
    public void Read_PlsOfWinamp_ReadsTheEntriesInTheOrderOfTheirNumbers()
    {
        const string Text = """
            [playlist]
            NumberOfEntries=3
            File2=C:\Music\Second.mp3
            Title2=Beta Singer - Ballad
            Length2=-1
            File1=C:\Music\01 - K.Flay - Blood in the Cut.mp3
            Length1=215
            File3=http://example.invalid/stream
            Title3=Radio
            Version=2
            """;

        PlaylistFileResult result = Read(Text, "winamp.pls");

        result.File!.Format.Should().Be(PlaylistFileFormat.Pls);
        ImportedPlaylist playlist = result.File.Playlists.Single();
        playlist.Name.Should().Be("winamp");
        playlist.Songs.Should().BeEquivalentTo(
        [
            new ImportedSong(
                "Blood in the Cut",
                ["K.Flay"],
                null,
                TimeSpan.FromSeconds(215),
                @"C:\Music\01 - K.Flay - Blood in the Cut.mp3"),
            new ImportedSong("Ballad", ["Beta Singer"], null, null, @"C:\Music\Second.mp3"),
            new ImportedSong("Radio", [], null, null, "http://example.invalid/stream"),
        ]);
    }

    [Test]
    public void Read_B4sOfWinamp_ReadsNameLengthAndPlaystring()
    {
        const string Text = """
            <?xml version="1.0" encoding='UTF-8' standalone="yes"?>
            <WinampXML>
            <playlist num_entries="2" label="Winamp 3 List">
            <entry Playstring="file:C:\Music\Blood.mp3">
            <Name>K.Flay - Blood in the Cut</Name>
            <Length>215000</Length>
            </entry>
            <entry Playstring="file:C:\Music\Beta Singer - Ballad.mp3"/>
            </playlist>
            </WinampXML>
            """;

        PlaylistFileResult result = Read(Text, "list.b4s");

        result.File!.Format.Should().Be(PlaylistFileFormat.B4s);
        ImportedPlaylist playlist = result.File.Playlists.Single();
        playlist.Name.Should().Be("Winamp 3 List");
        playlist.Songs.Should().BeEquivalentTo(
        [
            new ImportedSong(
                "Blood in the Cut",
                ["K.Flay"],
                null,
                TimeSpan.FromSeconds(215),
                @"file:C:\Music\Blood.mp3"),
            new ImportedSong("Ballad", ["Beta Singer"], null, null, @"file:C:\Music\Beta Singer - Ballad.mp3"),
        ]);
    }

    [Test]
    public void Read_Xspf_ReadsTracksWithCreatorAlbumAndDuration()
    {
        const string Text = """
            <?xml version="1.0" encoding="UTF-8"?>
            <playlist version="1" xmlns="http://xspf.org/ns/0/">
              <title>Shared</title>
              <trackList>
                <track>
                  <location>file:///music/K.Flay/Blood.flac</location>
                  <location>http://example.invalid/blood.mp3</location>
                  <title>Blood in the Cut</title>
                  <creator>K.Flay</creator>
                  <album>Solutions</album>
                  <duration>215000</duration>
                </track>
                <track><location>file:///music/Beta%20Singer%20-%20Ballad.ogg</location></track>
              </trackList>
            </playlist>
            """;

        PlaylistFileResult result = Read(Text, "shared.xspf");

        result.File!.Format.Should().Be(PlaylistFileFormat.Xspf);
        ImportedPlaylist playlist = result.File.Playlists.Single();
        playlist.Name.Should().Be("Shared");
        playlist.Songs[0].Should().BeEquivalentTo(new ImportedSong(
            "Blood in the Cut",
            ["K.Flay"],
            "Solutions",
            TimeSpan.FromSeconds(215),
            "file:///music/K.Flay/Blood.flac"));
        playlist.Songs[1].Should().BeEquivalentTo(
            new ImportedSong("Ballad", ["Beta Singer"], null, null, "file:///music/Beta%20Singer%20-%20Ballad.ogg"));
    }

    [Test]
    public void Read_Jspf_ReadsTracksOfThePlaylistObject()
    {
        const string Text = """
            {
              "playlist": {
                "title": "JSON Mix",
                "track": [
                  {
                    "location": ["file:///music/Blood.flac"],
                    "title": "Blood in the Cut",
                    "creator": "K.Flay",
                    "album": "Solutions",
                    "duration": 215000
                  },
                  { "location": "file:///music/Beta%20Singer%20-%20Ballad.ogg" }
                ]
              }
            }
            """;

        PlaylistFileResult result = Read(Text, "mix.jspf");

        result.File!.Format.Should().Be(PlaylistFileFormat.Jspf);
        ImportedPlaylist playlist = result.File.Playlists.Single();
        playlist.Name.Should().Be("JSON Mix");
        playlist.Songs.Should().BeEquivalentTo(
        [
            new ImportedSong(
                "Blood in the Cut",
                ["K.Flay"],
                "Solutions",
                TimeSpan.FromSeconds(215),
                "file:///music/Blood.flac"),
            new ImportedSong("Ballad", ["Beta Singer"], null, null, "file:///music/Beta%20Singer%20-%20Ballad.ogg"),
        ]);
    }

    [Test]
    public void Read_XmlWithAnEntityOfItsDocumentType_DoesNotExpandIt()
    {
        const string Text = """
            <?xml version="1.0"?>
            <!DOCTYPE smil [<!ENTITY secret SYSTEM "file:///etc/passwd">]>
            <smil><head><title>&secret;</title></head><body><seq><media src="a.mp3"/></seq></body></smil>
            """;

        PlaylistFileResult result = Read(Text, "evil.wpl");

        result.Status.Should().Be(PlaylistFileStatus.Unrecognized);
    }

    [TestCase("<smil><body><seq><media src=\"a.mp3\"></seq></smil>", "broken.wpl")]
    [TestCase("<html><body>no playlist</body></html>", "page.xml")]
    [TestCase("{\"playlist\": {\"track\": [", "broken.jspf")]
    public void Read_DamagedOrUnknownMarkup_IsUnrecognized(string text, string fileName)
    {
        Read(text, fileName).Status.Should().Be(PlaylistFileStatus.Unrecognized);
    }

    [Test]
    public void Read_FixedFormatWithoutEntries_IsEmpty()
    {
        Read("<asx version=\"3.0\"><title>None</title></asx>", "none.asx").Status
            .Should().Be(PlaylistFileStatus.Empty);
        Read("[playlist]\nNumberOfEntries=0\n", "none.pls").Status.Should().Be(PlaylistFileStatus.Empty);
    }

    private static PlaylistFileResult Read(string text, string fileName)
    {
        return PlaylistFileReader.Read(Encoding.UTF8.GetBytes(text), fileName, 500, 100_000);
    }
}
