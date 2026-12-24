using AwesomeAssertions;
using WaveMP.Core.CdRips.Discs;

namespace WaveMP.Core.CdRips.Tests.Discs;

[TestFixture]
public class DiscTocTests
{
    // Tables of contents with their disc IDs from the tests of the crate cdtoc (MIT), which checks its IDs against
    // libdiscid; the second one is a disc MusicBrainz lists under this ID. The crate writes the offsets in hexadecimal.
    private static readonly int[] _fourTracks = [0x96, 0x2D2B, 0x6256, 0xB327];

    private static readonly int[] _sixteenTracks =
    [
        0xB6, 0x5352, 0x62AC, 0x99D6, 0xE218, 0x12AC0, 0x135E7, 0x142E9, 0x178B0, 0x19D22, 0x1B0D0, 0x1E7FA, 0x22882,
        0x247DB, 0x27074, 0x2A1BD,
    ];

    [Test]
    public void DiscId_FourTracks_MatchesLibdiscid()
    {
        DiscToc toc = new(1, 0xD84A, _fourTracks);

        toc.DiscId().Should().Be("nljDXdC8B_pDwbdY1vZJvdrAZI4-");
    }

    [Test]
    public void DiscId_SixteenTracks_MatchesLibdiscid()
    {
        DiscToc toc = new(1, 0x2C0FB, _sixteenTracks);

        toc.DiscId().Should().Be("PQ02DnwdDaxgWEFSpAzI_IVBL3o-");
    }

    [Test]
    public void DiscId_Always_Has28CharactersOfTheAlphabetOfMusicBrainz()
    {
        DiscToc toc = new(1, 525, [150, 375]);

        toc.DiscId().Should().HaveLength(28).And.MatchRegex("^[A-Za-z0-9._]{27}-$");
    }

    [Test]
    public void DiscId_FirstTrackAboveOne_PutsTheOffsetsAtTheirTrackNumbers()
    {
        DiscToc fromOne = new(1, 525, [150, 375]);
        DiscToc fromTwo = new(2, 525, [150, 375]);

        fromTwo.DiscId().Should().NotBe(fromOne.DiscId());
        fromTwo.LastTrack.Should().Be(3);
    }

    [Test]
    public void LookupText_SixteenTracks_ListsFirstLastLeadOutAndOffsetsInDecimal()
    {
        DiscToc toc = new(1, 0x2C0FB, _sixteenTracks);

        toc.LookupText().Should().Be(
            "1+16+180475+182+21330+25260+39382+57880+76480+79335+82665+96432+105762+110800+124922+141442+149467"
            + "+159860+172477");
    }

    [Test]
    public void SectorsOf_Tracks_AreTheDistanceToTheNextTrackOrTheLeadOut()
    {
        DiscToc toc = new(1, 525, [150, 375]);

        toc.SectorsOf(0).Should().Be(225);
        toc.SectorsOf(1).Should().Be(150);
    }

    [Test]
    public void Check_ValidToc_HasNoProblem()
    {
        new DiscToc(1, 0x2C0FB, _sixteenTracks).Check().Should().BeNull();
    }

    [TestCase(0, 525, new[] { 150, 375 }, DiscTocProblem.FirstTrackOutOfRange)]
    [TestCase(100, 525, new[] { 150, 375 }, DiscTocProblem.FirstTrackOutOfRange)]
    [TestCase(1, 525, new int[0], DiscTocProblem.NoTracks)]
    [TestCase(99, 525, new[] { 150, 375 }, DiscTocProblem.TooManyTracks)]
    [TestCase(1, 525, new[] { 149, 375 }, DiscTocProblem.OffsetsNotAscending)]
    [TestCase(1, 525, new[] { 375, 375 }, DiscTocProblem.OffsetsNotAscending)]
    [TestCase(1, 375, new[] { 150, 375 }, DiscTocProblem.LeadOutOutOfRange)]
    [TestCase(1, DiscToc.MaxLeadOutOffset + 1, new[] { 150, 375 }, DiscTocProblem.LeadOutOutOfRange)]
    public void Check_InvalidToc_NamesTheProblem(int first, int leadOut, int[] offsets, DiscTocProblem problem)
    {
        new DiscToc(first, leadOut, offsets).Check().Should().Be(problem);
    }
}
