using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.Scanning.Genres;
using WaveMP.Core.Scanning.Upgrades;

namespace WaveMP.Core.Scanning.Extensions;

public static class ServiceProviderExtensions
{
    /// <summary>
    /// Carries out the changes of the library that the migrations left to the service (see
    /// <see cref="NameKeyUpgrader"/>, <see cref="SearchKeyUpgrader"/> and <see cref="SortKeyUpgrader"/>). Call it right
    /// after the migrations, before anything reads the library.
    /// </summary>
    public static async Task UpgradeWaveMpLibraryAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<NameKeyUpgrader>().RunAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<SearchKeyUpgrader>().RunAsync(cancellationToken);

        // Last: the sort keys come from the normalized names the upgrades above may have changed.
        await scope.ServiceProvider.GetRequiredService<SortKeyUpgrader>().RunAsync(cancellationToken);
    }

    /// <summary>
    /// Applies the placeholder genres of the library settings to the stored tracks (see
    /// <see cref="PlaceholderGenreApplier"/>), e.g. the list of a new version to a library scanned before. Call it
    /// after the settings were loaded, before the jobs are planned.
    /// </summary>
    public static async Task ApplyWaveMpPlaceholderGenresAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PlaceholderGenreApplier>().ApplyAsync(cancellationToken);
    }
}
