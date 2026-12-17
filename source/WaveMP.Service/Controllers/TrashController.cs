using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Trash.Services;
using WaveMP.Data.Queries;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The trash of the media folders, for admins only. WaveMP never deletes a media or picture file of a media folder
/// directly: it moves the file into the trash folder <c>.wavemp-trash</c> of its media source, under its original path
/// below a folder named by the time of the move. The scan, the file watcher and the organizer skip the trash folder.
/// Files stay there for the days of the settings (<c>/api/v1/settings/trash</c>, 30 by default); the job
/// <c>trash-cleanup</c> (every six hours and when started through StartJobRun) deletes them afterwards, records files
/// found in a trash folder without an entry and drops entries whose file is gone.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/trash")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class TrashController(ITrashService trash) : ControllerBase
{
    /// <summary>
    /// Lists the files in the trash.
    /// </summary>
    /// <param name="offset">Number of files to skip.</param>
    /// <param name="limit">Maximum number of files of the page.</param>
    /// <param name="sort">Sort key; TrashedAt by default.</param>
    /// <param name="direction">Sort direction; descending (the newest first) by default for TrashedAt, otherwise
    /// ascending.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of files.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet("files", Name = "ListTrashedFiles")]
    [ProducesResponseType<PageDto<TrashedFileDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<TrashedFileDto>>> ListTrashedFilesAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] TrashedFileSortDto? sort = null,
        [FromQuery] SortDirectionDto? direction = null,
        CancellationToken cancellationToken = default)
    {
        this.ValidateEnum(sort, nameof(sort));
        this.ValidateEnum(direction, nameof(direction));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        Page<TrashedFileItem> page = await trash.ListAsync(
            new TrashListRequest(offset, limit, sort?.ToEntity(), direction?.ToEntity()),
            cancellationToken);
        return Ok(page.ToDto(item => item.ToDto()));
    }

    /// <summary>
    /// Counts the files in the trash and adds up their sizes, for the overview and before the trash is emptied.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The number and the total size of the files, and how long they stay.</response>
    [HttpGet("summary", Name = "GetTrashSummary")]
    [ProducesResponseType<TrashSummaryDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<TrashSummaryDto>> GetTrashSummaryAsync(CancellationToken cancellationToken)
    {
        return Ok((await trash.SummarizeAsync(cancellationToken)).ToDto());
    }

    /// <summary>
    /// Puts a file of the trash back at its original path; the next scan (or the file watcher) adds it to the library
    /// again. A file at the original path is never replaced.
    /// </summary>
    /// <param name="id">Id of the file in the trash.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The file is back at its original path.</response>
    /// <response code="404">There is no file in the trash with this id (code <c>trash.file_not_found</c>).</response>
    /// <response code="409">Another file is at the original path (<c>trash.target_exists</c>), the folder of the
    /// media source is not there (<c>trash.source_unavailable</c>), the file is no longer in the trash folder
    /// (<c>trash.file_missing</c>), or the media folder cannot be written (<c>trash.not_writable</c>).</response>
    [HttpPost("files/{id:guid}/restorations", Name = "RestoreTrashedFile")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> RestoreTrashedFileAsync(Guid id, CancellationToken cancellationToken)
    {
        return await trash.RestoreAsync(id, cancellationToken) switch
        {
            TrashRestoreStatus.Restored => NoContent(),
            TrashRestoreStatus.NotFound => this.Problem(
                ProblemCodeDto.TrashFileNotFound,
                StatusCodes.Status404NotFound),
            TrashRestoreStatus.TargetExists => this.Problem(
                ProblemCodeDto.TrashTargetExists,
                StatusCodes.Status409Conflict),
            TrashRestoreStatus.SourceUnavailable => this.Problem(
                ProblemCodeDto.TrashSourceUnavailable,
                StatusCodes.Status409Conflict),
            TrashRestoreStatus.FileMissing => this.Problem(
                ProblemCodeDto.TrashFileMissing,
                StatusCodes.Status409Conflict),
            _ => this.Problem(ProblemCodeDto.TrashNotWritable, StatusCodes.Status409Conflict),
        };
    }

    /// <summary>
    /// Deletes a file of the trash for good. An entry whose file is already gone from the trash folder is removed as
    /// well.
    /// </summary>
    /// <param name="id">Id of the file in the trash.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The file is deleted.</response>
    /// <response code="404">There is no file in the trash with this id (code <c>trash.file_not_found</c>).</response>
    /// <response code="409">The folder of the media source is not there (<c>trash.source_unavailable</c>) or the file
    /// cannot be deleted (<c>trash.not_writable</c>).</response>
    [HttpDelete("files/{id:guid}", Name = "DeleteTrashedFile")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> DeleteTrashedFileAsync(Guid id, CancellationToken cancellationToken)
    {
        return await trash.DeleteAsync(id, cancellationToken) switch
        {
            TrashDeleteStatus.Deleted => NoContent(),
            TrashDeleteStatus.NotFound => this.Problem(
                ProblemCodeDto.TrashFileNotFound,
                StatusCodes.Status404NotFound),
            TrashDeleteStatus.SourceUnavailable => this.Problem(
                ProblemCodeDto.TrashSourceUnavailable,
                StatusCodes.Status409Conflict),
            _ => this.Problem(ProblemCodeDto.TrashNotWritable, StatusCodes.Status409Conflict),
        };
    }

    /// <summary>
    /// Empties the trash: deletes every file in it for good. Files whose media source is not there or that cannot be
    /// deleted stay and are counted.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">How many files were deleted and how many stay.</response>
    [HttpDelete("files", Name = "EmptyTrash")]
    [ProducesResponseType<TrashEmptyResultDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<TrashEmptyResultDto>> EmptyTrashAsync(CancellationToken cancellationToken)
    {
        return Ok((await trash.EmptyAsync(cancellationToken)).ToDto());
    }
}
