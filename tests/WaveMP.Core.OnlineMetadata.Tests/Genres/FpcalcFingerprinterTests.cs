using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WaveMP.Core.OnlineMetadata.Genres;
using WaveMP.Core.OnlineMetadata.Options;

namespace WaveMP.Core.OnlineMetadata.Tests.Genres;

/// <summary>
/// The fingerprints of fpcalc: its arguments, its answer and a missing program, which skips the step.
/// </summary>
[TestFixture]
public class FpcalcFingerprinterTests
{
    [Test]
    public void Arguments_AskForJsonAndTheLengthInSeconds()
    {
        FpcalcFingerprinter.Arguments("/media/a b.mp3", TimeSpan.FromSeconds(119.2))
            .Should().Equal("-json", "-length", "120", "/media/a b.mp3");
    }

    [Test]
    public void Parse_AnswerOfFpcalc_ReadsFingerprintAndDuration()
    {
        AudioFingerprint? fingerprint = FpcalcFingerprinter.Parse("""{"duration": 257.48, "fingerprint": "AQAA3k"}""");

        fingerprint.Should().Be(new AudioFingerprint("AQAA3k", TimeSpan.FromSeconds(257.48)));
    }

    [TestCase("")]
    [TestCase("not json")]
    [TestCase("""{"duration": 10}""")]
    [TestCase("""{"duration": 0, "fingerprint": "AQAA"}""")]
    [TestCase("""{"duration": 10, "fingerprint": ""}""")]
    [TestCase("[]")]
    public void Parse_AnswerWithoutFingerprint_IsNone(string output)
    {
        FpcalcFingerprinter.Parse(output).Should().BeNull();
    }

    [Test]
    public async Task CreateAsync_ProgramMissing_HasNoFingerprint()
    {
        FpcalcFingerprinter fingerprinter = new(
            Microsoft.Extensions.Options.Options.Create(new GenreLookupOptions
            {
                FpcalcPath = Path.Combine(Path.GetTempPath(), "wavemp-no-fpcalc-" + Guid.NewGuid().ToString("N")),
            }),
            NullLogger<FpcalcFingerprinter>.Instance);

        AudioFingerprint? first = await fingerprinter.CreateAsync("song.mp3");
        AudioFingerprint? second = await fingerprinter.CreateAsync("song.mp3");

        first.Should().BeNull();
        second.Should().BeNull();
    }
}
