using AwesomeAssertions;
using WaveMP.Core.StreamingServices.Authorizations;

namespace WaveMP.Core.StreamingServices.Tests.Authorizations;

/// <summary>
/// Proof Key for Code Exchange with the method S256 (RFC 7636).
/// </summary>
[TestFixture]
public class PkceCodesTests
{
    [Test]
    public void ChallengeOf_ExampleOfTheRfc_IsItsChallenge()
    {
        PkceCodes.ChallengeOf("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk")
            .Should().Be("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM");
    }

    [Test]
    public void CreateVerifier_EveryTime_IsANewVerifierOfUnreservedCharacters()
    {
        string[] verifiers = [.. Enumerable.Range(0, 100).Select(_ => PkceCodes.CreateVerifier())];

        verifiers.Should().OnlyContain(verifier => System.Text.RegularExpressions.Regex.IsMatch(
            verifier,
            "^[A-Za-z0-9._~-]{43,128}$"));
        verifiers.Should().OnlyHaveUniqueItems();
        PkceCodes.Method.Should().Be("S256");
    }
}
