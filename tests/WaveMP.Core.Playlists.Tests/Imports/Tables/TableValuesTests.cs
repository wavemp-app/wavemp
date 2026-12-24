using AwesomeAssertions;
using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Tests.Imports.Tables;

[TestFixture]
public class TableValuesTests
{
    [TestCase("369626", true, 369_626)]
    [TestCase("369626", false, 369_626)]
    [TestCase("215", false, 215_000)]
    [TestCase("157s", false, 157_000)]
    [TestCase("1500ms", false, 1_500)]
    [TestCase("3:05", false, 185_000)]
    [TestCase("1:02:03", false, 3_723_000)]
    [TestCase("PT3M5S", false, 185_000)]
    [TestCase("pt1h", false, 3_600_000)]
    public void Duration_KnownForms_AreRead(string value, bool milliseconds, long expected)
    {
        TableValues.Duration(value, milliseconds).Should().Be(TimeSpan.FromMilliseconds(expected));
    }

    [TestCase("")]
    [TestCase("-1")]
    [TestCase("0")]
    [TestCase("abc")]
    [TestCase("3:xx")]
    [TestCase("PTX")]
    public void Duration_OtherValues_AreUnknown(string value)
    {
        TableValues.Duration(value, false).Should().BeNull();
    }

    [TestCase("2013-05-17", 2013)]
    [TestCase("17.05.2013", 2013)]
    [TestCase("1999", 1999)]
    [TestCase("12345", null)]
    [TestCase("", null)]
    public void Year_OfDatesAndYears_IsRead(string value, int? expected)
    {
        TableValues.Year(value).Should().Be(expected);
    }

    [TestCase("3/12", 3)]
    [TestCase("07", 7)]
    [TestCase("0", null)]
    [TestCase("none", null)]
    public void Number_FirstWholeNumber_IsRead(string value, int? expected)
    {
        TableValues.Number(value).Should().Be(expected);
    }

    [Test]
    public void Artists_EscapedCommas_SplitTheValueAndKeepTheEscapedOnes()
    {
        TableValues.Artists([@"Tyler\, The Creator, Kali Uchis", "Guest"])
            .Should().Equal("Tyler, The Creator", "Kali Uchis", "Guest");
    }

    [Test]
    public void Artists_ValueWithoutEscapes_IsOneArtist()
    {
        TableValues.Artists(["Daft Punk, Pharrell Williams", " "]).Should().Equal("Daft Punk, Pharrell Williams");
    }
}
