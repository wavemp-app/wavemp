using System.Text;
using AwesomeAssertions;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Imports.Presets;
using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Tests.Imports.Presets;

/// <summary>
/// Every shipped preset against a synthetic export in the column layout of its sources (named in its data file).
/// </summary>
[TestFixture]
public class ShippedPresetsTests
{
    [Test]
    public void All_DataFiles_AreValidPresetsWithSources()
    {
        ShippedPresets.All.Select(preset => preset.Id)
            .Should().BeEquivalentTo(["exportify", "soundiiz", "tunemymusic"]);
        ShippedPresets.All.Should().OnlyContain(preset => preset.Kind == PresetKind.Shipped
            && preset.Sources.Count > 0
            && preset.Sources.All(source => source.StartsWith("https://", StringComparison.Ordinal))
            && preset.Columns.Any(column => column.Field == PlaylistField.Title));
        ShippedPresets.All.Select(preset => preset.Name).Should().BeInAscendingOrder(StringComparer.OrdinalIgnoreCase);
    }

    [Test]
    public void Exportify_EnglishExport_IsRecognizedAndMapped()
    {
        // The header of Exportify (README "Export Format", src/components/data/TracksBaseData.ts) with "Added By" and
        // "Added At" of a playlist; artists with a comma in their name are escaped.
        string text = Csv(
            [
                "Track URI", "Track Name", "Artist URI(s)", "Artist Name(s)", "Album URI", "Album Name",
                "Album Artist URI(s)", "Album Artist Name(s)", "Album Release Date", "Album Image URL", "Disc Number",
                "Track Number", "Track Duration (ms)", "Track Preview URL", "Explicit", "Popularity", "ISRC",
                "Added By", "Added At",
            ],
            [
                "spotify:track:1", "Get Lucky", "spotify:artist:1, spotify:artist:2", "Daft Punk, Pharrell Williams",
                "spotify:album:1", "Random Access Memories", "spotify:artist:1", "Daft Punk", "2013-05-17",
                "https://i.example.invalid/1", "1", "8", "369626", "", "false", "80", "USQX91300108",
                "spotify:user:dj", "2024-01-02T03:04:05Z",
            ],
            [
                "spotify:track:2", "Song", "spotify:artist:3", @"Tyler\, The Creator", "spotify:album:2", "Album",
                "spotify:artist:3", @"Tyler\, The Creator", "2017", "", "1", "3", "180000", "", "false", "50",
                "USAAA1700003", "", "",
            ]);

        MappedTable mapped = MapWithDetected(text, "exportify", "Liked Songs.csv");

        mapped.Songs[0].Should().BeEquivalentTo(new MappedSong(
            new ImportedSong(
                "Get Lucky",
                ["Daft Punk, Pharrell Williams"],
                "Random Access Memories",
                TimeSpan.FromMilliseconds(369626)),
            "Liked Songs",
            "Daft Punk",
            8,
            2013,
            "USQX91300108"));
        mapped.Songs[1].Song.Artists.Should().Equal("Tyler, The Creator");
    }

    [Test]
    public void Exportify_GermanExport_IsRecognizedByTheGermanNames()
    {
        // The German column names of Exportify (src/i18n/locales/de/translation.json).
        string text = Csv(
            [
                "Track-URI", "Track-Name", "Künstler-URI(s)", "Künstlername(n)", "Album-URI", "Album-Name",
                "Album-Künstler-URI(s)", "Album-Künstlername(n)", "Veröffentlichungsdatum des Albums",
                "Album-Bild-URL", "Disc-Nummer", "Track-Nummer", "Track-Dauer (ms)", "Track-Vorschau-URL",
                "Explizit", "Beliebtheit", "ISRC", "Hinzugefügt von", "Hinzugefügt am",
            ],
            [
                "spotify:track:1", "Grüße", "spotify:artist:1", "Die Ärzte", "spotify:album:1", "Geräusch",
                "spotify:artist:1", "Die Ärzte", "2003-09-29", "", "1", "2", "215000", "", "false", "40",
                "DEA000300002", "", "",
            ]);

        MappedTable mapped = MapWithDetected(text, "exportify", "Lieblingssongs.csv");

        mapped.Songs.Single().Should().BeEquivalentTo(new MappedSong(
            new ImportedSong("Grüße", ["Die Ärzte"], "Geräusch", TimeSpan.FromSeconds(215)),
            "Lieblingssongs",
            "Die Ärzte",
            2,
            2003,
            "DEA000300002"));
    }

    [Test]
    public void Soundiiz_PlaylistExport_IsRecognizedAndReadsDurationsInSeconds()
    {
        // The header of the example export of Soundiiz (https://soundiiz.com/data/fileExamples/playlistExport.csv),
        // with a byte order mark; the rows are synthetic.
        const string Text = "﻿title,artist,album,isrc,platform,trackId,duration,addedDate,addedBy,url\n"
            + "\"Song (feat. Guest)\",\"Band, Guest\",\"Album\",GB0000000001,deezer,123,157s,\"2024-01-01 04:00\",,"
            + "https://www.deezer.example.invalid/track/123\n"
            + "\"Other\",\"Singer\",\"\",,amazonmusic,B0,244s,\"2024-01-01 04:00\",,\n";

        MappedTable mapped = MapWithDetected(Text, "soundiiz", "Deezer Favourites.csv");

        mapped.Songs[0].Should().BeEquivalentTo(new MappedSong(
            new ImportedSong("Song (feat. Guest)", ["Band, Guest"], "Album", TimeSpan.FromSeconds(157)),
            "Deezer Favourites",
            Isrc: "GB0000000001"));
        mapped.Songs[1].Song.Duration.Should().Be(TimeSpan.FromSeconds(244));
    }

    [Test]
    public void Soundiiz_LikedSongsExport_WithoutAddedBy_IsRecognized()
    {
        // The header of the example export of liked songs (https://soundiiz.com/data/fileExamples/tracksExport.csv).
        const string Text = "title,artist,album,isrc,platform,trackId,duration,addedDate,url\n"
            + "Song,Band,Album,,amazonmusic,B0,274s,2024-01-01,\n";

        MapWithDetected(Text, "soundiiz", "liked.csv").Songs.Single().Song.Title.Should().Be("Song");
    }

    [Test]
    public void TuneMyMusic_Export_IsRecognizedAndSplitsIntoItsPlaylists()
    {
        // The column layout of an export of TuneMyMusic as documented by its sources, with the service-dependent
        // id column; the rows are synthetic.
        const string Text = """
            Track name,Artist name,Album,Playlist name,Type,ISRC,Spotify - id
            Song A,Artist A,Album A,Road Trip,Playlist,GB0000000001,1a
            "Song, B",Artist B,,Workout,Playlist,,
            Song C,Artist C,Album C,Road Trip,Playlist,,3c
            """;

        MappedTable mapped = MapWithDetected(Text, "tunemymusic", "My Spotify Library.csv");

        mapped.Playlists.Select(playlist => (playlist.Name, playlist.Songs.Count)).Should().Equal(
            ("Road Trip", 2),
            ("Workout", 1));
        mapped.Songs[0].Should().BeEquivalentTo(new MappedSong(
            new ImportedSong("Song A", ["Artist A"], "Album A"),
            "Road Trip",
            Isrc: "GB0000000001"));
    }

    [Test]
    public void Read_ExportOfAPreset_IsImportedWithoutAMapping()
    {
        const string Text = "title,artist,album,isrc,platform,trackId,duration,addedDate,url\n"
            + "Song,Band,Album,,x,1,60s,,\n";

        PlaylistFileResult result = PlaylistFileReader.Read(Encoding.UTF8.GetBytes(Text), "a.csv", 10, 100);

        result.File!.Playlists.Single().Songs.Single().Duration.Should().Be(TimeSpan.FromSeconds(60));
    }

    [TestCase("""{"name": "x", "format": "Csv", "sources": [], "columns": [{"field": "Title", "names": ["T"]}]}""")]
    [TestCase("""{"name": "x", "format": "Xml", "sources": ["s"], "columns": [{"field": "Title", "names": ["T"]}]}""")]
    [TestCase("""{"name": "x", "format": "Csv", "sources": ["s"], "columns": [{"field": "Album", "names": ["A"]}]}""")]
    [TestCase("""{"name": "x", "format": "Csv", "sources": ["s"], "columns": [{"field": "Title", "names": [""]}]}""")]
    [TestCase("""{"name": "x", "format": "Csv", "sources": ["s"], "columns": [{"field": "Song", "names": ["T"]}]}""")]
    [TestCase("not json")]
    public void Parse_InvalidDataFile_IsRefused(string json)
    {
        FluentActions.Invoking(() => ShippedPresets.Parse("broken", json)).Should().Throw<InvalidDataException>();
    }

    /// <summary>
    /// A CSV table with every field in quotes, as Exportify writes it.
    /// </summary>
    private static string Csv(params string[][] rows)
    {
        return string.Join('\n', rows.Select(row => string.Join(',', row.Select(field => $"\"{field}\""))));
    }

    private static MappedTable MapWithDetected(string text, string presetId, string fileName)
    {
        PlaylistFileContent file = PlaylistFileReader.Open(
            Encoding.UTF8.GetBytes(text),
            fileName,
            TableOptions.Detect)!;
        PlaylistTable table = file.Table!;
        PresetMatcher.Detect(table, ShippedPresets.All).Select(preset => preset.Id).Should().Equal(presetId);
        (PlaylistImportPreset? preset, IReadOnlyList<ColumnMapping> mapping) =
            PlaylistFileReader.Propose(table, ShippedPresets.All);
        preset!.Id.Should().Be(presetId);
        MappedTable mapped = PlaylistTableMapper.Map(table, mapping, file.DefaultName);
        mapped.Problems.Should().BeEmpty();
        return mapped;
    }
}
