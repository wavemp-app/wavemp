using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Protection;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Sources;
using WaveMP.Core.ServiceKeys.Tests.Fakes;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.ServiceKeys.Tests.Services;

[TestFixture]
public class ServiceKeyProviderTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private InMemoryServiceKeyRepository _repository = null!;
    private ServiceKeyProtector _protector = null!;
    private Dictionary<string, string?> _environment = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new InMemoryServiceKeyRepository();
        _protector = new ServiceKeyProtector(new ReversingDataProtector());
        _environment = [];
        ServiceCollection services = new();
        services.AddSingleton<IServiceKeyRepository>(_repository);
        _services = services.BuildServiceProvider();
    }

    [TearDown]
    public void TearDown()
    {
        _services.Dispose();
    }

    [Test]
    public async Task GetAsync_StoredKeys_ReadsThemOnceUntilTheyChange()
    {
        await StoreAsync(ExternalService.FanartTv, "first");
        ServiceKeyProvider provider = CreateProvider();

        ServiceKeyValues? first = await provider.GetAsync(ExternalService.FanartTv);
        await StoreAsync(ExternalService.FanartTv, "second");
        ServiceKeyValues? cached = await provider.GetAsync(ExternalService.FanartTv);
        provider.Invalidate(ExternalService.FanartTv);
        ServiceKeyValues? changed = await provider.GetAsync(ExternalService.FanartTv);

        first![ServiceKeyField.ApiKey].Should().Be("first");
        cached![ServiceKeyField.ApiKey].Should().Be("first");
        changed![ServiceKeyField.ApiKey].Should().Be("second");
    }

    [Test]
    public async Task GetAsync_NothingStored_IsNull()
    {
        (await CreateProvider().GetAsync(ExternalService.LastFm)).Should().BeNull();
    }

    [Test]
    public async Task GetAsync_IncompleteKeys_AreNull()
    {
        await _repository.SaveAsync(
            null,
            ExternalService.LastFm,
            _protector.Protect(new ServiceKeyValues(
                new Dictionary<ServiceKeyField, string> { [ServiceKeyField.ApiKey] = "key" })),
            _now);

        (await CreateProvider().GetAsync(ExternalService.LastFm)).Should().BeNull();
    }

    [Test]
    public async Task GetAsync_UnreadableKeys_AreNull()
    {
        await _repository.SaveAsync(null, ExternalService.FanartTv, "lost keys", _now);

        (await CreateProvider().GetAsync(ExternalService.FanartTv)).Should().BeNull();
    }

    [Test]
    public async Task GetAsync_KeysInTheEnvironment_ComeFirst()
    {
        await _repository.SaveAsync(
            null,
            ExternalService.LastFm,
            _protector.Protect(new ServiceKeyValues(new Dictionary<ServiceKeyField, string>
            {
                [ServiceKeyField.ApiKey] = "stored",
                [ServiceKeyField.SharedSecret] = "stored",
            })),
            _now);
        _environment[ServiceKeyCatalog.LastFmApiKeyVariable] = "fromEnvironment";
        _environment[ServiceKeyCatalog.LastFmSharedSecretVariable] = "secret";

        ServiceKeyValues? values = await CreateProvider().GetAsync(ExternalService.LastFm);

        values![ServiceKeyField.ApiKey].Should().Be("fromEnvironment");
    }

    [Test]
    public async Task GetForProfileAsync_KeysOfTheProfile_AreReadForThatProfileOnly()
    {
        var profile = Guid.NewGuid();
        var other = Guid.NewGuid();
        _repository.Users.Add(profile);
        _repository.Users.Add(other);
        await _repository.SaveAsync(profile, ExternalService.Spotify, SpotifyKeys("first"), _now);
        ServiceKeyProvider provider = CreateProvider();

        ServiceKeyValues? first = await provider.GetForProfileAsync(profile, ExternalService.Spotify);
        await _repository.SaveAsync(profile, ExternalService.Spotify, SpotifyKeys("second"), _now);
        ServiceKeyValues? changed = await provider.GetForProfileAsync(profile, ExternalService.Spotify);

        first![ServiceKeyField.ClientId].Should().Be("first");
        changed![ServiceKeyField.ClientId].Should().Be("second");
        (await provider.GetForProfileAsync(other, ExternalService.Spotify)).Should().BeNull();
        (await provider.GetAsync(ExternalService.Spotify)).Should().BeNull();
    }

    [Test]
    public async Task GetForProfileAsync_ServiceOfTheServer_IsNull()
    {
        await StoreAsync(ExternalService.FanartTv, "server");

        (await CreateProvider().GetForProfileAsync(Guid.NewGuid(), ExternalService.FanartTv)).Should().BeNull();
    }

    private string SpotifyKeys(string clientId)
    {
        return _protector.Protect(new ServiceKeyValues(new Dictionary<ServiceKeyField, string>
        {
            [ServiceKeyField.ClientId] = clientId,
            [ServiceKeyField.ClientSecret] = "secret",
        }));
    }

    private async Task StoreAsync(ExternalService service, string apiKey)
    {
        await _repository.SaveAsync(
            null,
            service,
            _protector.Protect(new ServiceKeyValues(
                new Dictionary<ServiceKeyField, string> { [ServiceKeyField.ApiKey] = apiKey })),
            _now);
    }

    private ServiceKeyProvider CreateProvider()
    {
        return new ServiceKeyProvider(
            ServiceKeyCatalog.Default,
            new ServiceKeyEnvironment(new ConfigurationBuilder().AddInMemoryCollection(_environment).Build()),
            _protector,
            _services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ServiceKeyProvider>.Instance);
    }
}
