using AwesomeAssertions;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Protection;
using WaveMP.Core.ServiceKeys.Tests.Fakes;
using WaveMP.Core.ServiceKeys.Values;

namespace WaveMP.Core.ServiceKeys.Tests.Protection;

[TestFixture]
public class ServiceKeyProtectorTests
{
    private ReversingDataProtector _dataProtector = null!;
    private ServiceKeyProtector _protector = null!;

    [SetUp]
    public void SetUp()
    {
        _dataProtector = new ReversingDataProtector();
        _protector = new ServiceKeyProtector(_dataProtector);
    }

    [Test]
    public void Protect_Values_HidesThemAndReadsThemBack()
    {
        ServiceKeyValues values = new(new Dictionary<ServiceKeyField, string>
        {
            [ServiceKeyField.ApiKey] = "TheApiKey",
            [ServiceKeyField.SharedSecret] = "TheSecret",
        });

        string protectedValues = _protector.Protect(values);

        protectedValues.Should().NotContain("TheApiKey").And.NotContain("TheSecret");
        ServiceKeyValues read = _protector.Unprotect(protectedValues)!;
        read.ToDictionary().Should().BeEquivalentTo(values.ToDictionary());
        _dataProtector.Purposes.Should().Equal(ServiceKeyProtector.Purpose);
    }

    [Test]
    public void Unprotect_DataItDidNotProtect_IsNull()
    {
        _protector.Unprotect("plain text").Should().BeNull();
    }

    [Test]
    public void Unprotect_ProtectedTextThatIsNoKeys_IsNull()
    {
        string protectedText = Convert.ToBase64String(new ReversingDataProtector().Protect("not json"u8.ToArray()));
        string webSafe = protectedText.TrimEnd('=').Replace('+', '-').Replace('/', '_');

        _protector.Unprotect(webSafe).Should().BeNull();
    }

    [Test]
    public void Unprotect_FieldOfANewerVersion_IsLeftOut()
    {
        string protectedJson = ProtectText("""{"ApiKey":"key","FutureField":"value"}""");

        ServiceKeyValues values = _protector.Unprotect(protectedJson)!;

        values.Fields.Should().Equal(ServiceKeyField.ApiKey);
    }

    [Test]
    public void ToString_Values_NeverShowsThem()
    {
        ServiceKeyValues values = new(new Dictionary<ServiceKeyField, string> { [ServiceKeyField.ApiKey] = "Secret1" });

        values.ToString().Should().NotContain("Secret1").And.Contain("ApiKey");
    }

    private string ProtectText(string text)
    {
        // The string overload of Data Protection encodes the bytes as web-safe Base64 without padding.
        byte[] bytes = _dataProtector.Protect(System.Text.Encoding.UTF8.GetBytes(text));
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
