using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WaveMP.Core.Radio.Selections;
using WaveMP.Core.Radio.Services;

namespace WaveMP.Core.Radio.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the radios: endless music chosen from the library and the listening of the profile
    /// (<see cref="IRadioService"/>). Needs <c>AddWaveMpData</c> and <c>AddWaveMpUsers</c>.
    /// </summary>
    public static IServiceCollection AddWaveMpRadio(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IRadioSelector, RadioSelector>();
        services.AddScoped<IRadioService, RadioService>();

        return services;
    }
}
