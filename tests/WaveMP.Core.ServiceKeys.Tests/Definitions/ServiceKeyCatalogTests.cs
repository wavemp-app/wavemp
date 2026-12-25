using AwesomeAssertions;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Data.Entities;

namespace WaveMP.Core.ServiceKeys.Tests.Definitions;

[TestFixture]
public class ServiceKeyCatalogTests
{
    private const string PrivateKey = """
        -----BEGIN PRIVATE KEY-----
        MIGTAgEAMBMGByqGSM49AgEGCCqGSM49AwEHBHkwdwIBAQQg0123456789abcdef
        ghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ+/0123456789abcd==
        -----END PRIVATE KEY-----
        """;

    [Test]
    public void Default_Spotify_IsTheAppOfEachProfile()
    {
        ServiceKeyDefinition spotify = ServiceKeyCatalog.Default.Find(ExternalService.Spotify)!;

        spotify.Scope.Should().Be(ServiceKeyScope.Profile);
        spotify.Fields.Select(field => field.Field)
            .Should().Equal(ServiceKeyField.ClientId, ServiceKeyField.ClientSecret);
        spotify.HasEnvironmentVariables.Should().BeFalse();
        ServiceKeyCatalog.Default.Of(ServiceKeyScope.Profile).Should().ContainSingle()
            .Which.Should().BeSameAs(spotify);
    }

    [Test]
    public void Default_AppleMusic_IsTheMusicKitKeyOfTheServer()
    {
        ServiceKeyDefinition appleMusic = ServiceKeyCatalog.Default.Find(ExternalService.AppleMusic)!;

        appleMusic.Scope.Should().Be(ServiceKeyScope.Server);
        appleMusic.Fields.Select(field => field.Field)
            .Should().Equal(ServiceKeyField.TeamId, ServiceKeyField.KeyId, ServiceKeyField.PrivateKey);
        appleMusic.HasEnvironmentVariables.Should().BeFalse();
    }

    [TestCase(PrivateKey, true)]
    [TestCase("-----BEGIN PRIVATE KEY-----\r\nABCD+/==\r\n-----END PRIVATE KEY-----", true)]
    [TestCase("-----BEGIN PRIVATE KEY-----ABCD-----END PRIVATE KEY-----", false)]
    [TestCase("-----BEGIN RSA PRIVATE KEY-----\nABCD\n-----END RSA PRIVATE KEY-----", false)]
    [TestCase("-----BEGIN PRIVATE KEY-----\nAB\"CD\n-----END PRIVATE KEY-----", false)]
    [TestCase("ABCD", false)]
    public void PrivateKey_Pattern_AcceptsOnlyAKeyInPemFormat(string value, bool accepted)
    {
        ServiceKeyFieldDefinition field = ServiceKeyCatalog.Default.Find(ExternalService.AppleMusic)!
            .Find(ServiceKeyField.PrivateKey)!;

        field.Pattern.IsMatch(value).Should().Be(accepted);
        field.MaxLength.Should().Be(ServiceKeyCatalog.MaxPrivateKeyLength);
    }

    [Test]
    public void Default_YouTube_IsTheOAuthClientOfTheServer()
    {
        ServiceKeyDefinition youTube = ServiceKeyCatalog.Default.Find(ExternalService.YouTube)!;

        youTube.Scope.Should().Be(ServiceKeyScope.Server);
        youTube.Fields.Select(field => (field.Field, field.MaxLength)).Should().Equal(
            (ServiceKeyField.ClientId, ServiceKeyCatalog.MaxGoogleClientIdLength),
            (ServiceKeyField.ClientSecret, ServiceKeyCatalog.MaxGoogleClientSecretLength));
        youTube.HasEnvironmentVariables.Should().BeFalse();
    }

    [TestCase(ServiceKeyField.ClientId, "123456789012-abc123def456ghi789.apps.googleusercontent.com", true)]
    [TestCase(ServiceKeyField.ClientId, "abc.apps.googleusercontent.com", false)]
    [TestCase(ServiceKeyField.ClientId, "123-abc.apps.googleusercontent.com.example.com", false)]
    [TestCase(ServiceKeyField.ClientSecret, "GOCSPX-a1B2_c3D4-e5F6", true)]
    [TestCase(ServiceKeyField.ClientSecret, "GOCSPX secret", false)]
    [TestCase(ServiceKeyField.ClientSecret, "secret\r\nX-Header: 1", false)]
    public void YouTubeKeys_Pattern_AcceptsOnlyTheFormatsOfGoogle(ServiceKeyField name, string value, bool accepted)
    {
        ServiceKeyCatalog.Default.Find(ExternalService.YouTube)!.Find(name)!.Pattern.IsMatch(value)
            .Should().Be(accepted);
    }

    [TestCase(ServiceKeyField.ClientId, "0123456789abcdef0123456789ABCDEF", true)]
    [TestCase(ServiceKeyField.ClientSecret, "secret with spaces", false)]
    [TestCase(ServiceKeyField.ClientSecret, "secret\r\nX-Header: 1", false)]
    public void SpotifyKeys_Pattern_AcceptsOnlyLettersAndDigits(ServiceKeyField name, string value, bool accepted)
    {
        ServiceKeyCatalog.Default.Find(ExternalService.Spotify)!.Find(name)!.Pattern.IsMatch(value)
            .Should().Be(accepted);
    }
}
