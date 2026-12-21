using Microsoft.AspNetCore.Mvc.Filters;
using WaveMP.Core.Streaming.Usages;

namespace WaveMP.Service.Filters;

/// <summary>
/// Registers the response that sends a file of the song named by the route value <c>id</c> as a stream of the song
/// while it is sent (<see cref="TrackStreamRegistry"/>), so automatic organizing does not move its files meanwhile.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TrackStreamUsageAttribute : Attribute, IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.RouteData.Values.TryGetValue("id", out object? value)
            && Guid.TryParse(value?.ToString(), out Guid trackId))
        {
            using IDisposable stream = context.HttpContext.RequestServices
                .GetRequiredService<TrackStreamRegistry>()
                .Begin(trackId);
            await next();
            return;
        }

        await next();
    }
}
