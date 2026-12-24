using AwesomeAssertions;
using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Tests.Imports.Tables;

[TestFixture]
public class ColumnGuesserTests
{
    [Test]
    public void Guess_UsualNames_FillTheirFields()
    {
        PlaylistTable table = DelimitedTableReader.Read(
            "Track Name,Artist Name(s),Album Name,Track Duration (ms),Playlist,ISRC,Location,Extra\nA,B,C,1,P,I,L,E\n",
            TableOptions.Detect,
            false)!;

        ColumnGuesser.Guess(table).Select(column => column.Field).Should().Equal(
            PlaylistField.Title,
            PlaylistField.Artists,
            PlaylistField.Album,
            PlaylistField.Duration,
            PlaylistField.Playlist,
            PlaylistField.Isrc,
            PlaylistField.Path,
            PlaylistField.Ignore);
    }

    [Test]
    public void Guess_SeveralColumnsForOneField_TakesTheFirst()
    {
        PlaylistTable table = DelimitedTableReader.Read("Title,Song\nA,B\n", TableOptions.Detect, false)!;

        ColumnGuesser.Guess(table).Select(column => column.Field)
            .Should().Equal(PlaylistField.Title, PlaylistField.Ignore);
    }

    [Test]
    public void Guess_TableWithoutHeader_MapsNothing()
    {
        PlaylistTable table = DelimitedTableReader.Read("A,B\nC,D\n", TableOptions.Detect, false)!;

        ColumnGuesser.Guess(table).Should().OnlyContain(column => column.Field == PlaylistField.Ignore);
    }

    [TestCase("Künstler", true)]
    [TestCase("TRACK_NAME", true)]
    [TestCase("Popularity", false)]
    public void IsKnownName_ComparesWithoutCaseAndPunctuation(string name, bool known)
    {
        ColumnGuesser.IsKnownName(name).Should().Be(known);
    }
}
