using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Cleanup.Plans;
using WaveMP.Core.Cleanup.Services;
using WaveMP.Data.Queries;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The clean-up of the library, for admins only: files without a link to the library, by category (see
/// LibraryCleanupCategory), first as a preview and removed only for the categories the admin confirms. Files of the
/// media folders go into the trash of their media folder (see ListTrashedFiles), files of the data folder and empty
/// folders are deleted, the cache is cleared. The trash folders and the import folder are never touched, and only
/// active media folders that are available are looked at.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/library-cleanup")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class LibraryCleanupController(ILibraryCleanupService cleanup) : ControllerBase
{
    /// <summary>
    /// Looks at the media folders, the data folder and the cache and counts the files of every category with their
    /// total size. Changes nothing. The files of a category come page by page from ListLibraryCleanupFiles.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">Every category with the number and size of its files.</response>
    [HttpGet(Name = "GetLibraryCleanup")]
    [ProducesResponseType<LibraryCleanupDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<LibraryCleanupDto>> GetLibraryCleanupAsync(CancellationToken cancellationToken)
    {
        return Ok((await cleanup.PreviewAsync(cancellationToken)).ToDto());
    }

    /// <summary>
    /// Lists the files of a category as GetLibraryCleanup found them last, sorted by media folder and path (empty
    /// folders the deepest first). If that was more than ten minutes ago, the folders are looked at again. Changes
    /// nothing.
    /// </summary>
    /// <param name="category">The category.</param>
    /// <param name="offset">Number of files to skip.</param>
    /// <param name="limit">Maximum number of files of the page.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of files.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet("files", Name = "ListLibraryCleanupFiles")]
    [ProducesResponseType<PageDto<LibraryCleanupFileDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<LibraryCleanupFileDto>>> ListLibraryCleanupFilesAsync(
        [FromQuery, Required] LibraryCleanupCategoryDto? category,
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        this.ValidateEnum(category, nameof(category));
        if (!ModelState.IsValid || category is not { } value)
        {
            return ValidationProblem();
        }

        Page<CleanupItem> page = await cleanup.ListAsync(value.ToCategory(), offset, limit, cancellationToken);
        return Ok(page.ToDto(item => item.ToDto()));
    }

    /// <summary>
    /// Removes the files of the categories, after the admin confirmed them. The folders are looked at again first, so
    /// exactly the files the categories have now go: files of the media folders into the trash (reason CleanedUp),
    /// files of the data folder and empty folders for good, the cache is cleared. Files that cannot be removed stay
    /// and are counted. Waits a few seconds for a running scan or organize run.
    /// </summary>
    /// <param name="request">The categories.</param>
    /// <param name="cancellationToken">Aborts the request until the removal starts.</param>
    /// <response code="200">What was removed per category.</response>
    /// <response code="400">No category, more than 32 or an unknown one (code <c>request.invalid</c>).</response>
    /// <response code="409">A scan or an organize run works on the media folders (code <c>cleanup.busy</c>);
    /// nothing was removed.</response>
    [HttpPost("removals", Name = "RemoveLibraryCleanupFiles")]
    [Consumes("application/json")]
    [ProducesResponseType<LibraryCleanupResultDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<LibraryCleanupResultDto>> RemoveLibraryCleanupFilesAsync(
        LibraryCleanupRemovalRequestDto request,
        CancellationToken cancellationToken)
    {
        CleanupRemovalResult result = await cleanup.RemoveAsync(
            [.. request.Categories.Select(category => category.ToCategory())],
            cancellationToken);
        return result.Status == CleanupRemovalStatus.Busy
            ? this.Problem(ProblemCodeDto.CleanupBusy, StatusCodes.Status409Conflict)
            : Ok(result.ToDto());
    }
}
