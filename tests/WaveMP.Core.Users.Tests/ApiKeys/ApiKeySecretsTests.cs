using AwesomeAssertions;
using WaveMP.Core.Users.ApiKeys;

namespace WaveMP.Core.Users.Tests.ApiKeys;

[TestFixture]
public class ApiKeySecretsTests
{
    [Test]
    public void Generate_ReturnsKeysOfTheValidFormThatDiffer()
    {
        string first = ApiKeySecrets.Generate();
        string second = ApiKeySecrets.Generate();

        first.Should().StartWith(ApiKeySecrets.Prefix).And.HaveLength(ApiKeySecrets.Length);
        ApiKeySecrets.HasValidForm(first).Should().BeTrue();
        second.Should().NotBe(first);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("wmp_short")]
    [TestCase("abc_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [TestCase("wmp_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa-")]
    public void HasValidForm_OtherText_ReturnsFalse(string? key)
    {
        ApiKeySecrets.HasValidForm(key).Should().BeFalse();
    }

    [Test]
    public void Hash_ReturnsLowerCaseSha256Hex()
    {
        string hash = ApiKeySecrets.Hash("abc");

        hash.Should().Be("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
    }

    [Test]
    public void VisiblePart_ReturnsThePrefixAndEightCharacters()
    {
        ApiKeySecrets.VisiblePart("wmp_ABCDEFGHijklmnop").Should().Be("wmp_ABCDEFGH");
    }
}
