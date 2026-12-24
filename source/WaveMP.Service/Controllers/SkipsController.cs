using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Streaming.Histories;
using WaveMP.Data.Entities;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The skips of the profile of the current session: songs it moved on from before the play counted for the history.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyPermission(ApiKeyPermission.ControlPlayback)]
[Route("api/v1/me/skips")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class SkipsController(ISkipHistoryService skips) : ControllerBase
{
    /// <summary>
    /// Records that the profile skipped a song: the user moved on to another song (next, another song of the queue)
    /// before the play counted for the history (see CreateMyHistoryEntry). Songs a profile skips often come less often
    /// on its radios. Skips are private and never listed; songs that failed to play are no skips.
    /// </summary>
    /// <param name="request">The skip.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The skip was recorded.</response>
    /// <response code="400">The request is invalid, for example skippedAt in the future or older than seven days
    /// (code <c>request.invalid</c>).</response>
    /// <response code="404">The song does not exist (code <c>track.not_found</c>) or the profile was deleted in the
    /// meantime (code <c>user.not_found</c>).</response>
    [HttpPost(Name = "CreateMySkip")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> CreateMySkipAsync(CreateSkipDto request, CancellationToken cancellationToken)
    {
        SkipStatus status = await skips.RecordAsync(
            User.GetUserId(),
            request.TrackId,
            request.SkippedAt,
            cancellationToken);
        switch (status)
        {
            case SkipStatus.InvalidSkippedAt:
                ModelState.AddValidationError("skippedAt", ValidationErrorCodeDto.InvalidValue);
                return ValidationProblem();
            case SkipStatus.TrackNotFound:
                return this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound);
            default:
                return NoContent();
        }
    }
}
