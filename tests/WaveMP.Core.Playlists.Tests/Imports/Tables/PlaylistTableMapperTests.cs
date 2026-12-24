using AwesomeAssertions;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Tests.Imports.Tables;

[TestFixture]
public class PlaylistTableMapperTests
{
    [Test]
    public void Map_AllFields_GiveTheSongsWithTheirValues()
    {
        PlaylistTable table = Table(
            "Pos;Name;Artist;Guest;Album;Album artist;Time (ms);No;Released;ISRC;File;List",
            "2;Song B;Band;;Album;Band;1500;2/10;2013-05-17;GB0000000002;C:\\b.mp3;Mix",
            "1;Song A;;;Album;Various;185000;1;2013;GB0000000001;;Mix",
            "1;Song C;Band;Guest;;;;;;;;Other");

        MappedTable mapped = PlaylistTableMapper.Map(
            table,
            Mapping(
                PlaylistField.Position,
                PlaylistField.Title,
                PlaylistField.Artists,
                PlaylistField.Artists,
                PlaylistField.Album,
                PlaylistField.AlbumArtist,
                PlaylistField.Duration,
                PlaylistField.TrackNumber,
                PlaylistField.Year,
                PlaylistField.Isrc,
                PlaylistField.Path,
                PlaylistField.Playlist),
            "file");

        mapped.Problems.Should().BeEmpty();
        mapped.Songs[0].Should().BeEquivalentTo(new MappedSong(
            new ImportedSong("Song B", ["Band"], "Album", TimeSpan.FromMilliseconds(1500), @"C:\b.mp3"),
            "Mix",
            "Band",
            2,
            2013,
            "GB0000000002",
            2));
        mapped.Songs[1].Song.Artists.Should().Equal("Various");
        mapped.Songs[2].Song.Artists.Should().Equal("Band", "Guest");
        mapped.Playlists.Select(playlist => playlist.Name).Should().Equal("Mix", "Other");
        mapped.Playlists[0].Songs.Select(song => song.Title).Should().Equal("Song A", "Song B");
    }

    [Test]
    public void Map_WithoutPlaylistColumn_PutsAllSongsInThePlaylistOfTheFile()
    {
        MappedTable mapped = PlaylistTableMapper.Map(
            Table("Title", "A", "", "B"),
            Mapping(PlaylistField.Title),
            "My File");

        mapped.Playlists.Single().Should().BeEquivalentTo(
            new ImportedPlaylist("My File", [new ImportedSong("A", []), new ImportedSong("B", [])]));
    }

    [Test]
    public void Map_WithoutTitle_CannotBeImported()
    {
        MappedTable mapped = PlaylistTableMapper.Map(Table("A;B", "x;y"), Mapping(PlaylistField.Artists), "f");

        mapped.Problems.Should().Equal(new MappingProblem(MappingProblemCode.TitleRequired));
        mapped.Songs.Should().BeEmpty();
        mapped.Mapping.Select(column => column.Field).Should().Equal(PlaylistField.Artists, PlaylistField.Ignore);
    }

    [Test]
    public void Map_TwoColumnsForOneField_IsAProblemAndTheFirstCounts()
    {
        MappedTable mapped = PlaylistTableMapper.Map(
            Table("A;B", "first;second"),
            Mapping(PlaylistField.Title, PlaylistField.Title),
            "f");

        mapped.Problems.Should().Equal(new MappingProblem(MappingProblemCode.DuplicateField, PlaylistField.Title));
        mapped.Songs.Single().Song.Title.Should().Be("first");
    }

    [Test]
    public void Map_NoRowWithTitle_HasNoSongs()
    {
        MappedTable mapped = PlaylistTableMapper.Map(Table("A;B", ";x"), Mapping(PlaylistField.Title), "f");

        mapped.Problems.Should().Equal(new MappingProblem(MappingProblemCode.NoSongs));
    }

    [Test]
    public void Map_KeysTheTableDoesNotHave_AreIgnored()
    {
        MappedTable mapped = PlaylistTableMapper.Map(
            Table("A", "x"),
            [new ColumnMapping("1", PlaylistField.Title), new ColumnMapping("9", PlaylistField.Album)],
            "f");

        mapped.Mapping.Should().Equal(new ColumnMapping("1", PlaylistField.Title));
        mapped.Songs.Single().Song.Album.Should().BeNull();
    }

    [Test]
    public void Map_DurationColumnWithoutUnit_CountsSmallNumbersAsSeconds()
    {
        MappedTable mapped = PlaylistTableMapper.Map(
            Table("Title;Duration", "A;215", "B;215000"),
            Mapping(PlaylistField.Title, PlaylistField.Duration),
            "f");

        mapped.Songs.Select(song => song.Song.Duration).Should().Equal(
            TimeSpan.FromSeconds(215),
            TimeSpan.FromSeconds(215));
    }

    private static PlaylistTable Table(params string[] lines)
    {
        return DelimitedTableReader.Read(
            string.Join('\n', lines),
            new TableOptions(TableDelimiter.Semicolon, true),
            false)!;
    }

    private static List<ColumnMapping> Mapping(params PlaylistField[] fields)
    {
        return [.. fields.Select((field, index) => new ColumnMapping((index + 1).ToString(), field))];
    }
}
