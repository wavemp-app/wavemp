using AwesomeAssertions;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Tests.Imports.Tables;

[TestFixture]
public class DelimitedTableReaderTests
{
    [TestCase("Title,Artist\nSong A,Artist A\n", TableDelimiter.Comma)]
    [TestCase("Title;Artist\nSong, A;Artist A\n", TableDelimiter.Semicolon)]
    [TestCase("Title\tArtist\nSong; A\tArtist, A\n", TableDelimiter.Tab)]
    [TestCase("Title|Artist|Album\nSong, A|Artist; A|Album\n", TableDelimiter.Pipe)]
    public void Read_AnySeparator_IsDetectedFromTheLines(string text, TableDelimiter delimiter)
    {
        PlaylistTable table = Read(text);

        table.Delimiter.Should().Be(delimiter);
        table.Columns.Select(column => column.Name).Should().StartWith(["Title", "Artist"]);
        table.Rows.Should().ContainSingle();
    }

    [Test]
    public void Read_QuotedFieldsWithSeparatorsLineBreaksAndQuotes_KeepsThem()
    {
        PlaylistTable table = Read("\"Title\",\"Artist\"\n\"Say \"\"Hi\"\",\nthen leave\",\"A, B\"\n");

        IReadOnlyList<IReadOnlyList<string>> row = table.Rows.Single();
        row[0].Should().Equal("Say \"Hi\",\nthen leave");
        row[1].Should().Equal("A, B");
    }

    [Test]
    public void Read_FirstLineWithKnownNames_IsTheHeader()
    {
        PlaylistTable table = Read("Song;Interpret\nBallad;Beta Singer\n");

        table.HasHeader.Should().BeTrue();
        table.Columns.Select(column => (column.Key, column.Name)).Should().Equal(("1", "Song"), ("2", "Interpret"));
        table.Columns[0].Samples.Should().Equal("Ballad");
    }

    [Test]
    public void Read_FirstLineWithTextAboveNumbers_IsTheHeader()
    {
        PlaylistTable table = Read("Foo,Bar\nBallad,215\nSong,180\n");

        table.HasHeader.Should().BeTrue();
        table.Rows.Should().HaveCount(2);
    }

    [Test]
    public void Read_TableWithoutHeader_NamesTheColumnsByNumber()
    {
        PlaylistTable table = Read("Beta Singer,Ballad,3:05\nK.Flay,Blood in the Cut,3:35\n");

        table.HasHeader.Should().BeFalse();
        table.Columns.Select(column => (column.Key, column.Name)).Should().Equal(
            ("1", null),
            ("2", null),
            ("3", null));
        table.Rows.Should().HaveCount(2);
        table.Columns[1].Samples.Should().Equal("Ballad", "Blood in the Cut");
    }

    [Test]
    public void Read_GivenSeparatorAndHeader_ReplaceTheDetection()
    {
        PlaylistTable table = DelimitedTableReader.Read(
            "Title;Artist\nA;B\n",
            new TableOptions(TableDelimiter.Comma, false),
            false)!;

        table.Delimiter.Should().Be(TableDelimiter.Comma);
        table.HasHeader.Should().BeFalse();
        table.Columns.Should().ContainSingle();
        table.Rows.Should().HaveCount(2);
    }

    [Test]
    public void Read_TsvName_ReadsTabsAsTsv()
    {
        PlaylistTable table = DelimitedTableReader.Read("Title\tArtist, Name\nA\tB, C\n", TableOptions.Detect, true)!;

        table.Format.Should().Be(PlaylistFileFormat.Tsv);
        table.Delimiter.Should().Be(TableDelimiter.Tab);
        table.Columns.Select(column => column.Name).Should().Equal("Title", "Artist, Name");
    }

    [Test]
    public void Read_RowsOfDifferentLengths_HaveAllColumnsAndEmptyCells()
    {
        PlaylistTable table = Read("Title,Artist,Album\nA\nB,C,D,E\n");

        table.Columns.Should().HaveCount(4);
        table.Rows[0][1].Should().BeEmpty();
        table.Rows[1][3].Should().Equal("E");
    }

    [Test]
    public void Read_TextWithoutContent_IsNoTable()
    {
        DelimitedTableReader.Read("\n \n", TableOptions.Detect, false).Should().BeNull();
    }

    private static PlaylistTable Read(string text)
    {
        return DelimitedTableReader.Read(text, TableOptions.Detect, false)!;
    }
}
