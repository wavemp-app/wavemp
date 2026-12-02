using AwesomeAssertions;
using WaveMP.Data.Texts;

namespace WaveMP.Data.Tests.Texts;

[TestFixture]
public class SortGroupsTests
{
    [TestCase("Abba", "A")]
    [TestCase("abba", "A")]
    [TestCase("zappa", "Z")]
    [TestCase("\u00c9lan", "E")]
    [TestCase("E\u0301lan", "E")]
    [TestCase("\u00e4rzte", "A")]
    [TestCase("\u00d6sterreich", "O")]
    [TestCase("\u00d1and\u00fa", "N")]
    [TestCase("\u0130stanbul", "I")]
    // Symbols, emojis, punctuation and spaces at the start do not count.
    [TestCase("\ud83c\udfb5 Chillout Chillstep Mix", "C")]
    [TestCase("\ud83d\ude00\ud83d\ude00 Happy", "H")]
    [TestCase("(What's the Story) Morning Glory?", "W")]
    [TestCase("...And Justice for All", "A")]
    [TestCase("#1 Hits", "1")]
    [TestCase("!!! (Chk Chk Chk)", "C")]
    [TestCase("\"Heroes\"", "H")]
    [TestCase(" Space", "S")]
    [TestCase("\u00bfQui\u00e9n?", "Q")]
    [TestCase("K.Flay", "K")]
    // Digits are groups of their own.
    [TestCase("2Pac", "2")]
    [TestCase("50 Cent", "5")]
    [TestCase("1999", "1")]
    // Compatibility forms count as their plain letter or digit.
    [TestCase("\uff21rt", "A")]
    [TestCase("\ufb01ve", "F")]
    [TestCase("\ud835\udcd0\ud835\udcd1", "A")]
    // Other scripts are groups of their own, in upper case where the script has cases.
    [TestCase("\u0427\u0430\u0439\u0444", "\u0427")]
    [TestCase("\u0436\u0430\u043d\u043d\u0430", "\u0416")]
    [TestCase("\u03a9mega", "\u03a9")]
    [TestCase("\u03c9mega", "\u03a9")]
    [TestCase("\u6771\u4eac", "\u6771")]
    [TestCase("\u304c\u304e", "\u304b")]
    [TestCase("\u05e9\u05dc\u05d5\u05dd", "\u05e9")]
    [TestCase("\u00d8resund", "\u00d8")]
    [TestCase("\u00df", "\u00df")]
    // Names without any letter or digit go to "#".
    [TestCase("!!!", "#")]
    [TestCase("\u00f7", "#")]
    [TestCase("\ud83c\udfb5", "#")]
    [TestCase("\ud83c\udfb5 \ud83c\udfb6", "#")]
    [TestCase("...", "#")]
    [TestCase("\u2460", "#")]
    [TestCase(" ", "#")]
    [TestCase("", "#")]
    [TestCase(null, "#")]
    public void OfName_Name_IsTheFirstLetterOrDigitOfItsKey(string? name, string expected)
    {
        SortGroups.OfName(name).Should().Be(expected);
    }

    [Test]
    public void Of_KeyWithoutLetterOrDigit_IsOther()
    {
        SortGroups.Of(NameKeys.Of("\ud83c\udfb5 \u2665")).Should().Be(SortGroups.Other);
    }

    [Test]
    public void Of_EveryGroup_FitsTheColumn()
    {
        string[] names = ["\ud835\udcd0", "\ud840\udc00", "\u00df", "\u01c6", "\u0149"];

        names.Select(SortGroups.OfName).Should().OnlyContain(group => group.Length <= SortGroups.MaxLength);
    }

    [Test]
    public void Of_SameKey_SameGroupAsTheNameItCameFrom()
    {
        string key = NameKeys.Of("\ud83c\udfb5 Chillout")!;

        SortGroups.Of(key).Should().Be(SortGroups.OfName("Chillout")).And.Be("C");
    }
}
