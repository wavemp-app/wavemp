using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Library.Reviews;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Service.Dtos;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The copy-protected files of the media folders, for the review area of the admins. The scan marks an audio or video
/// file whose sound or picture is protected by a copy protection (DRM) with the issue <c>file.protected</c>: no song
/// plays it, and a file without another audio or video file of its base name forms no song. The import rejects such
/// files with the code <c>protected</c>. WaveMP never removes or gets around the protection.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/protected-files")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class ProtectedFilesController(IProtectedFileService files) : ControllerBase
{
    /// <summary>
    /// Lists the copy-protected audio and video files, sorted by media source and path.
    /// </summary>
    /// <param name="offset">Number of files to skip.</param>
    /// <param name="limit">Maximum number of files of the page.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of files.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListProtectedFiles")]
    [ProducesResponseType<PageDto<ProtectedFileDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<ProtectedFileDto>>> ListProtectedFilesAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        Page<ProtectedFileRow> page = await files.ListAsync(offset, limit, cancellationToken);
        return Ok(page.ToDto(row => row.ToDto()));
    }
}
