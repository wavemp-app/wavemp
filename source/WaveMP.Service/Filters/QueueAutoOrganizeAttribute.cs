using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using WaveMP.Core.Organizing.Automatic;
using WaveMP.Data.Entities;

namespace WaveMP.Service.Filters;

/// <summary>
/// After a successful change (status 2xx) of the song or album named by the route value <c>id</c>, queues the song (or
/// every song of the album) for automatic organizing; nothing is queued while automatic organizing is off.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class QueueAutoOrganizeAttribute(AutoOrganizeTrigger trigger, bool album = false)
    : Attribute, IAsyncActionFilter
{
    public AutoOrganizeTrigger Trigger { get; } = trigger;

    /// <summary>
    /// Whether the route value <c>id</c> names an album instead of a song.
    /// </summary>
    public bool Album { get; } = album;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ActionExecutedContext executed = await next();
        if ((executed.Exception is not null && !executed.ExceptionHandled)
            || !IsSuccess(executed.Result)
            || !context.ActionArguments.TryGetValue("id", out object? value)
            || value is not Guid id)
        {
            return;
        }

        // The change is done; the song is queued even if the client is gone by now.
        IAutoOrganizeService autoOrganize = context.HttpContext.RequestServices
            .GetRequiredService<IAutoOrganizeService>();
        if (Album)
        {
            await autoOrganize.EnqueueAlbumAsync(id, Trigger, CancellationToken.None);
        }
        else
        {
            await autoOrganize.EnqueueAsync([id], Trigger, CancellationToken.None);
        }
    }

    private static bool IsSuccess(IActionResult? result)
    {
        int? status = result switch
        {
            ObjectResult objectResult => objectResult.StatusCode ?? StatusCodes.Status200OK,
            IStatusCodeActionResult statusResult => statusResult.StatusCode,
            _ => null,
        };
        return status is >= 200 and < 300;
    }
}
