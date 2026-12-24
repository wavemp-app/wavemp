using System.Text;
using AwesomeAssertions;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Tests.Imports.Tables;

[TestFixture]
public class JsonTableReaderTests
{
    [Test]
    public void Open_ArrayOfSongs_OffersTheirValuesByPath()
    {
        const string Text = """
            [
              { "title": "Blood in the Cut", "artist": { "name": "K.Flay" }, "length": 215 },
              { "title": "Ballad", "artist": { "name": "Beta Singer" }, "tags": ["slow", "live"] }
            ]
            """;

        PlaylistTable table = Open(Text);

        table.Format.Should().Be(PlaylistFileFormat.Json);
        table.HasHeader.Should().BeTrue();
        table.Columns.Select(column => column.Key).Should().Equal("title", "artist.name", "length", "tags[]");
        table.Columns[1].Samples.Should().Equal("K.Flay", "Beta Singer");
        table.Rows[1][3].Should().Equal("slow", "live");
        table.Rows[1][2].Should().BeEmpty();
    }

    [Test]
    public void Open_SongsWithArraysOfArtists_TakesTheSongsAsRecordsAndTheArtistsAsValues()
    {
        // Every song has two artists: the array of artists has more objects than the array of songs.
        const string Text = """
            {
              "items": [
                { "track": { "name": "Get Lucky", "duration_ms": 369626,
                  "album": { "name": "RAM", "artists": [{ "name": "Daft Punk" }] },
                  "artists": [{ "name": "Daft Punk" }, { "name": "Pharrell Williams" }] } },
                { "track": { "name": "Song", "duration_ms": 1000,
                  "album": { "name": "Album", "artists": [{ "name": "Band" }] },
                  "artists": [{ "name": "Band" }, { "name": "Guest" }] } }
              ]
            }
            """;

        PlaylistTable table = Open(Text);

        table.Rows.Should().HaveCount(2);
        int artists = table.Columns.ToList().FindIndex(column => column.Key == "track.artists[].name");
        table.Rows[0][artists].Should().Equal("Daft Punk", "Pharrell Williams");
        IReadOnlyList<ColumnMapping> guess = ColumnGuesser.Guess(table);
        guess.Where(column => column.Field != PlaylistField.Ignore)
            .Select(column => (column.Column, column.Field))
            .Should().BeEquivalentTo(
            [
                ("track.name", PlaylistField.Title),
                ("track.duration_ms", PlaylistField.Duration),
                ("track.album.name", PlaylistField.Album),
                ("track.album.artists[].name", PlaylistField.AlbumArtist),
                ("track.artists[].name", PlaylistField.Artists),
            ]);
    }

    [Test]
    public void Open_PlaylistsWithItems_OffersTheNameOfThePlaylistAsOuterValue()
    {
        const string Text = """
            {
              "playlists": [
                { "name": "Party", "items": [
                  { "track": { "trackName": "Song A", "artistName": "Artist A" } },
                  { "track": { "trackName": "Song B", "artistName": "Artist B" } } ] },
                { "name": "Chill", "items": [
                  { "track": { "trackName": "Song C", "artistName": "Artist C" } } ] }
              ]
            }
            """;

        PlaylistTable table = Open(Text);

        table.Columns.Select(column => column.Key).Should().Equal("track.trackName", "track.artistName", "../name");
        MappedTable mapped = PlaylistTableMapper.Map(table, ColumnGuesser.Guess(table), "file");
        mapped.Problems.Should().BeEmpty();
        mapped.Playlists.Select(playlist => (playlist.Name, playlist.Songs.Count)).Should().Equal(
            ("Party", 2),
            ("Chill", 1));
        mapped.Songs[2].Song.Artists.Should().Equal("Artist C");
    }

    [Test]
    public void Open_JsonWithoutObjectsInAnArray_IsUnrecognized()
    {
        PlaylistFileReader.Open(Encoding.UTF8.GetBytes("""{"a": [1, 2]}"""), "x.json", TableOptions.Detect)
            .Should().BeNull();
    }

    private static PlaylistTable Open(string text)
    {
        return PlaylistFileReader.Open(Encoding.UTF8.GetBytes(text), "songs.json", TableOptions.Detect)!.Table!;
    }
}
