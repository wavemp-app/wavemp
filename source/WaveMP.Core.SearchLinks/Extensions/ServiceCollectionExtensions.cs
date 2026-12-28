using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.SearchLinks.Services;

namespace WaveMP.Core.SearchLinks.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the search pages of "Search on ...". Needs the settings of <c>AddWaveMpSettings</c> and the
    /// repositories of <c>AddWaveMpData</c>.
    /// </summary>
    public static IServiceCollection AddWaveMpSearchLinks(this IServiceCollection services)
    {
        services.AddScoped<ISearchLinkService, SearchLinkService>();
        return services;
    }
}
