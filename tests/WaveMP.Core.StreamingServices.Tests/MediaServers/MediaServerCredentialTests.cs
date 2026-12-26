using AwesomeAssertions;
using WaveMP.Core.StreamingServices.MediaServers;
using WaveMP.Core.StreamingServices.MediaServers.Models;

namespace WaveMP.Core.StreamingServices.Tests.MediaServers;

/// <summary>
/// The records that carry the credentials of media servers never show them as text, e.g. in a log message.
/// </summary>
[TestFixture]
public class MediaServerCredentialTests
{
    private const string Address = "http://secret-host.home:32400/";
    private const string Secret = "secret-token-0123456789";
    private const string Salt = "secret-salt-9876";
    private const string UserName = "secret-user";

    [Test]
    public void ToString_Credential_HidesAddressUserAndSecrets()
    {
        MediaServerCredential credential = new(
            MediaServerKind.Subsonic,
            new Uri(Address),
            Secret,
            Salt,
            UserName,
            "secret-user-id",
            "Navidrome",
            "0123456789abcdef");

        ShouldHideSecrets(credential.ToString());
        credential.ToString().Should().NotContain("secret-user-id");
    }

    [Test]
    public void ToString_Login_HidesAddressUserAndSecret()
    {
        ShouldHideSecrets(new MediaServerLogin(Address, UserName, Secret).ToString());
    }

    [Test]
    public void ToString_IdentityAndSignIn_HideTheSecrets()
    {
        MediaServerIdentity identity = new("Navidrome", Address + "\n" + UserName, UserName, "id-1", Secret, Salt);

        ShouldHideSecrets(identity.ToString());
        ShouldHideSecrets(new MediaServerSignIn(MediaServerConnectStatus.Connected, identity).ToString());
    }

    private static void ShouldHideSecrets(string text)
    {
        text.Should().NotContain(Secret)
            .And.NotContain(Salt)
            .And.NotContain(UserName)
            .And.NotContain("secret-host");
    }
}
