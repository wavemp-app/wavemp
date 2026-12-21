using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Streaming.Usages;

namespace WaveMP.Service.Filters;

/// <summary>
/// Sends a file of a song and registers it as a stream of the song while it is sent
/// (<see cref="TrackStreamRegistry"/>), for results whose song is not named by the route, e.g. those of the Subsonic
/// API.
/// </summary>
/// <param name="inner">The result that sends the file.</param>
/// <param name="trackId">The song.</param>
public sealed class TrackStreamResult(IActionResult inner, Guid trackId) : IActionResult
{
    public async Task ExecuteResultAsync(ActionContext context)
    {
        using IDisposable stream = context.HttpContext.RequestServices
            .GetRequiredService<TrackStreamRegistry>()
            .Begin(trackId);
        await inner.ExecuteResultAsync(context);
    }
}
