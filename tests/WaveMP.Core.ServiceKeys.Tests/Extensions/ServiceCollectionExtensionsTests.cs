using AwesomeAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Extensions;
using WaveMP.Core.ServiceKeys.Imports;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Tests.Fakes;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.ServiceKeys.Tests.Extensions;

[TestFixture]
public class ServiceCollectionExtensionsTests
{
    [Test]
    public void AddWaveMpServiceKeys_WithItsDependencies_ResolvesAllServices()
    {
        using ServiceProvider provider = CreateServices().BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
        using IServiceScope scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<IServiceKeyService>().Should().NotBeNull();
        scope.ServiceProvider.GetRequiredService<LegacyServiceKeyImporter>().Should().NotBeNull();
        provider.GetRequiredService<IServiceKeyProvider>().Should().NotBeNull();
        provider.GetRequiredService<ServiceKeyCatalog>().Should().BeSameAs(ServiceKeyCatalog.Default);
    }

    [Test]
    public async Task InitializeWaveMpServiceKeysAsync_Always_RunsTheImport()
    {
        ServiceCollection services = CreateServices();
        IServiceKeyImportRepository imports = Substitute.For<IServiceKeyImportRepository>();
        services.AddScoped(_ => imports);
        await using ServiceProvider provider = services.BuildServiceProvider();

        await provider.InitializeWaveMpServiceKeysAsync();

        await imports.Received(1).ImportAsync(
            LegacyServiceKeyImporter.FanartTv,
            Arg.Any<Func<string, string>>(),
            Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task GetAsync_OfTheProvider_ReadsTheKeysSavedByTheService()
    {
        await using ServiceProvider provider = CreateServices().BuildServiceProvider();
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IServiceKeyService>().SaveAsync(
                null,
                ExternalService.FanartTv,
                new Dictionary<ServiceKeyField, string?> { [ServiceKeyField.ApiKey] = "Key1" });
        }

        (await provider.GetRequiredService<IServiceKeyProvider>().GetAsync(ExternalService.FanartTv))!
            [ServiceKeyField.ApiKey].Should().Be("Key1");
    }

    private static ServiceCollection CreateServices()
    {
        ServiceCollection services = new();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddSingleton<IDataProtectionProvider>(new ReversingDataProtector());
        InMemoryServiceKeyRepository repository = new();
        services.AddScoped<IServiceKeyRepository>(_ => repository);
        services.AddScoped(_ => Substitute.For<IServiceKeyImportRepository>());
        services.AddWaveMpServiceKeys();
        return services;
    }
}
