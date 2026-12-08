using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Core.StreamingServices.AppleMusic;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Tests.Fakes;
using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.Tests.AppleMusic;

[TestFixture]
public class AppleMusicTests
{
    private ECDsa _key = null!;
    private StreamingHarness _harness = null!;

    [SetUp]
    public void SetUp()
    {
        _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        _harness = new StreamingHarness();
    }

    [TearDown]
    public void TearDown()
    {
        _harness.Dispose();
        _key.Dispose();
    }

    [Test]
    public void Sign_P256Key_IsAJsonWebTokenAppleCanVerify()
    {
        DateTimeOffset issued = _harness.Clock.GetUtcNow();

        string token = AppleMusicTokenSigner.Sign(Key(), issued, issued.AddHours(12))!;

        string[] parts = token.Split('.');
        parts.Should().HaveCount(3);
        using var header = JsonDocument.Parse(Decode(parts[0]));
        header.RootElement.GetProperty("alg").GetString().Should().Be("ES256");
        header.RootElement.GetProperty("kid").GetString().Should().Be("KEY1234567");
        using var payload = JsonDocument.Parse(Decode(parts[1]));
        payload.RootElement.GetProperty("iss").GetString().Should().Be("TEAM123456");
        payload.RootElement.GetProperty("iat").GetInt64().Should().Be(issued.ToUnixTimeSeconds());
        payload.RootElement.GetProperty("exp").GetInt64().Should().Be(issued.AddHours(12).ToUnixTimeSeconds());
        _key.VerifyData(
                Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]),
                Decode(parts[2]),
                HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation)
            .Should().BeTrue();
    }

    [Test]
    public void Sign_KeyThatIsNoP256Key_IsNull()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        DateTimeOffset now = _harness.Clock.GetUtcNow();

        AppleMusicTokenSigner.Sign(Key(other.ExportPkcs8PrivateKeyPem()), now, now.AddHours(1)).Should().BeNull();
        AppleMusicTokenSigner.Sign(Key("-----BEGIN PRIVATE KEY-----\nAAAA\n-----END PRIVATE KEY-----"), now, now)
            .Should().BeNull();
        AppleMusicTokenSigner.IsValidKey(_key.ExportPkcs8PrivateKeyPem()).Should().BeTrue();
    }

    [Test]
    public async Task DeveloperTokens_Key_AreKeptUntilAnHourBeforeTheyExpire()
    {
        SetKey(Key());
        IAppleMusicDeveloperTokens tokens = _harness.Get<IAppleMusicDeveloperTokens>();

        AppleMusicDeveloperToken first = (await tokens.GetAsync()).Value!;
        _harness.Clock.Advance(TimeSpan.FromHours(10));
        AppleMusicDeveloperToken kept = (await tokens.GetAsync()).Value!;
        _harness.Clock.Advance(TimeSpan.FromHours(1.5));
        AppleMusicDeveloperToken renewed = (await tokens.GetAsync()).Value!;

        first.ExpiresAt.Should().Be(new DateTimeOffset(2026, 12, 9, 0, 0, 0, TimeSpan.Zero));
        kept.Should().BeSameAs(first);
        renewed.Token.Should().NotBe(first.Token);
        renewed.ExpiresAt.Should().Be(_harness.Clock.GetUtcNow() + IAppleMusicDeveloperTokens.Lifetime);
    }

    [Test]
    public async Task DeveloperTokens_KeyChanged_AreSignedWithTheNewKey()
    {
        SetKey(Key());
        IAppleMusicDeveloperTokens tokens = _harness.Get<IAppleMusicDeveloperTokens>();
        AppleMusicDeveloperToken first = (await tokens.GetAsync()).Value!;

        SetKey(Key() with { KeyId = "KEY7654321" });
        AppleMusicDeveloperToken second = (await tokens.GetAsync()).Value!;

        second.Token.Should().NotBe(first.Token);
        Encoding.UTF8.GetString(Decode(second.Token.Split('.')[0])).Should().Contain("KEY7654321");
    }

    [Test]
    public async Task DeveloperTokens_NoKeyOrUnreadableKey_AreNotConfigured()
    {
        IAppleMusicDeveloperTokens tokens = _harness.Get<IAppleMusicDeveloperTokens>();

        (await tokens.GetAsync()).Status.Should().Be(StreamingStatus.NotConfigured);
        SetKey(Key("-----BEGIN PRIVATE KEY-----\nAAAA\n-----END PRIVATE KEY-----"));
        (await tokens.GetAsync()).Status.Should().Be(StreamingStatus.NotConfigured);
    }

    [TestCase(HttpStatusCode.OK, ServiceKeyTestResult.Working)]
    [TestCase(HttpStatusCode.Unauthorized, ServiceKeyTestResult.Rejected)]
    [TestCase(HttpStatusCode.Forbidden, ServiceKeyTestResult.Rejected)]
    [TestCase(HttpStatusCode.ServiceUnavailable, ServiceKeyTestResult.Unavailable)]
    public async Task Tester_AnswerOfApple_IsTheResult(HttpStatusCode status, ServiceKeyTestResult expected)
    {
        _harness.Web.OnJson("https://api.music.apple.com/v1/storefronts/us", "{\"data\": []}", status);

        ServiceKeyTestResult result = await Tester().TestAsync(Values(Key()));

        result.Should().Be(expected);
        string authorization = _harness.Web.Requests.Single().Headers["Authorization"];
        authorization.Should().StartWith("Bearer ");
        authorization.Split('.').Should().HaveCount(3);
    }

    [Test]
    public async Task Tester_UnreadableKey_IsRejectedWithoutAskingApple()
    {
        ServiceKeyTestResult result = await Tester().TestAsync(
            Values(Key("-----BEGIN PRIVATE KEY-----\nAAAA\n-----END PRIVATE KEY-----")));

        result.Should().Be(ServiceKeyTestResult.Rejected);
        _harness.Web.Requests.Should().BeEmpty();
    }

    [Test]
    public void Key_ToString_HidesThePrivateKey()
    {
        Key().ToString().Should().NotContain("PRIVATE").And.Contain("TEAM123456");
    }

    private AppleMusicKey Key(string? privateKey = null)
    {
        return new AppleMusicKey("TEAM123456", "KEY1234567", privateKey ?? _key.ExportPkcs8PrivateKeyPem());
    }

    private IServiceKeyTester Tester()
    {
        return _harness.Get<IEnumerable<IServiceKeyTester>>()
            .Single(tester => tester.Service == ExternalService.AppleMusic);
    }

    private void SetKey(AppleMusicKey key)
    {
        _harness.Keys.GetAsync(ExternalService.AppleMusic, Arg.Any<CancellationToken>()).Returns(Values(key));
    }

    private static ServiceKeyValues Values(AppleMusicKey key)
    {
        return new ServiceKeyValues(new Dictionary<ServiceKeyField, string>
        {
            [ServiceKeyField.TeamId] = key.TeamId,
            [ServiceKeyField.KeyId] = key.KeyId,
            [ServiceKeyField.PrivateKey] = key.PrivateKey,
        });
    }

    private static byte[] Decode(string part)
    {
        string padded = part.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(padded.PadRight(padded.Length + ((4 - (padded.Length % 4)) % 4), '='));
    }
}
